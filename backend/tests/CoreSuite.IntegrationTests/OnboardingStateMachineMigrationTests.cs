using CoreSuite.Modules.Hr;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>The data migration of slice 13 maps the old candidate statuses onto the new list and loses nothing (AC-13.6).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class OnboardingStateMachineMigrationTests(ApiFactory factory)
{
    private sealed record Row(string Status, bool RequireReview);

    [Fact]
    [Trait("AC", "AC-13.6")]
    public async Task Every_old_status_maps_to_its_new_one_and_no_candidate_or_audit_row_is_lost()
    {
        // A second database in the same PostgreSQL container, migrated step by step; the API's own database is untouched.
        var connectionString = new NpgsqlConnectionStringBuilder(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"))
        {
            Database = $"migration_{Guid.NewGuid():N}",
        }.ConnectionString;
        var options = new DbContextOptionsBuilder<HrDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema))
            .Options;
        await using var db = new HrDbContext(new AsyncLocalMultiTenantContextAccessor<TenantInfo>(), options);
        var migrator = db.GetService<IMigrator>();
        try
        {
            await migrator.MigrateAsync("AddContractTemplates");
            var legacy = new (string Status, bool Converted)[]
            {
                ("Draft", false), ("ChangesRequested", false), ("Submitted", false), ("PendingReview", false),
                ("Approved", true), ("Approved", false), ("Rejected", false),
            };
            var ids = new List<Guid>();
            // Foreign-key triggers off for this transaction: a converted candidate needs no employee row for the mapping to be tested.
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                await db.Database.ExecuteSqlAsync($"SET LOCAL session_replication_role = replica");
                foreach (var (status, converted) in legacy)
                {
                    var id = Guid.NewGuid();
                    ids.Add(id);
                    var token = new string('a', 32) + id.ToString("N");
                    Guid? employeeId = converted ? Guid.NewGuid() : null;
                    await db.Database.ExecuteSqlAsync(
                        $"""
                        INSERT INTO hr.candidates (id, full_name, position_title, email, status, token_hash, token_expires_at, converted_employee_id, review_note, created_at, updated_at)
                        VALUES ({id}, 'Jane Doe', 'Cook', 'ciphertext', {status}, {token}, now(), {employeeId}, 'kept note', now(), now());
                        INSERT INTO hr.audit_logs (id, entity_type, entity_id, action, to_status, actor, occurred_at)
                        VALUES ({Guid.NewGuid()}, 'Candidate', {id}, 'Created', {status}, 'admin', now());
                        """);
                    if (employeeId is not null)
                    {
                        // The later migration of slice 39 adds the foreign key again and checks the rows: a converted candidate has its employee.
                        await db.Database.ExecuteSqlAsync(
                            $"""
                            INSERT INTO hr.employees (id, candidate_id, full_name, email, position_title, lifecycle_status, created_at, updated_at)
                            VALUES ({employeeId}, {id}, 'Jane Doe', 'ciphertext', 'Cook', 'Active', now(), now());
                            """);
                    }
                }

                await transaction.CommitAsync();
            }

            await migrator.MigrateAsync();

            var rows = new List<Row>();
            foreach (var id in ids)
            {
                rows.Add(await db.Database.SqlQuery<Row>(
                    $"""SELECT status AS "Status", require_review_before_contract AS "RequireReview" FROM hr.candidates WHERE id = {id}""").SingleAsync());
            }

            Assert.Equal(
                [
                    new Row("Invited", false), new Row("Invited", false), new Row("PendingReview", true), new Row("PendingReview", true),
                    new Row("Active", false), new Row("ReadyForActivation", false), new Row("Rejected", false),
                ],
                rows);
            // Nothing is lost: the notes, the audit rows (with the statuses as they were written) and the new columns' defaults.
            Assert.Equal(7, await db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM hr.candidates WHERE review_note = 'kept note'""").SingleAsync());
            Assert.Equal(7, await db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM hr.audit_logs WHERE entity_type = 'Candidate'""").SingleAsync());
            Assert.Equal(7, await db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM hr.candidates WHERE start_date IS NULL AND contract_template_version_id IS NULL""").SingleAsync());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
