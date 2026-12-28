using CoreSuite.Modules.Hr;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>The data migration of slice 46: the status rename and the backfill of the status before an offboarding, in two tenants.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class Slice46MigrationTests(ApiFactory factory)
{
    private sealed record Row(string Value);

    [Fact]
    [Trait("AC", "AC-46.1")]
    [Trait("AC", "AC-46.26")]
    public async Task Rejected_becomes_closed_and_open_offboardings_get_their_earlier_status_from_the_history()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(factory.OwnerConnectionString) { Database = $"migration_{Guid.NewGuid():N}" }.ConnectionString;
        var options = new DbContextOptionsBuilder<HrDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema))
            .Options;
        await using var db = new HrDbContext(new AsyncLocalMultiTenantContextAccessor<TenantInfo>(), options);
        var migrator = db.GetService<IMigrator>();
        try
        {
            await migrator.MigrateAsync("Slice42CompanyNameSignOff");
            var candidates = new List<Guid>();
            var employees = new List<Guid>();
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                await db.Database.ExecuteSqlAsync($"SET LOCAL session_replication_role = replica");
                foreach (var tenant in new[] { "tenant-a", "tenant-b" })
                {
                    var candidate = Guid.NewGuid();
                    candidates.Add(candidate);
                    await db.Database.ExecuteSqlAsync(
                        $"""
                        INSERT INTO hr.candidates (id, tenant_id, full_name, position_title, email, status, token_hash, token_expires_at, require_review_before_contract, created_at, updated_at)
                        VALUES ({candidate}, {tenant}, 'Jane', 'Cook', 'ciphertext', 'Rejected', {candidate.ToString("N") + candidate.ToString("N")}, now(), false, now(), now())
                        """);
                    // With a history row, without one, and one that is not offboarding at all.
                    foreach (var (status, from) in new[] { ("OffboardingInProgress", "OnboardingInProgress"), ("OffboardingInProgress", null), ("Active", "OnboardingInProgress") })
                    {
                        var employee = Guid.NewGuid();
                        employees.Add(employee);
                        await db.Database.ExecuteSqlAsync(
                            $"""
                            INSERT INTO hr.employees (id, tenant_id, candidate_id, full_name, email, position_title, lifecycle_status, created_at, updated_at)
                            VALUES ({employee}, {tenant}, {Guid.NewGuid()}, 'Jane', 'ciphertext', 'Cook', {status}, now(), now())
                            """);
                        if (from is not null)
                        {
                            await db.Database.ExecuteSqlAsync(
                                $"""
                                INSERT INTO hr.audit_logs (id, tenant_id, entity_type, entity_id, action, from_status, to_status, actor, occurred_at)
                                VALUES ({Guid.NewGuid()}, {tenant}, 'Employee', {employee}, 'OffboardingStarted', {from}, 'OffboardingInProgress', 'admin', now())
                                """);
                        }
                    }
                }

                await transaction.CommitAsync();
            }

            await migrator.MigrateAsync();

            foreach (var id in candidates)
            {
                Assert.Equal("Closed", (await db.Database.SqlQuery<Row>($"""SELECT status AS "Value" FROM hr.candidates WHERE id = {id}""").SingleAsync()).Value);
            }

            var stored = new List<string>();
            foreach (var id in employees)
            {
                stored.Add((await db.Database.SqlQuery<Row>(
                    $"""SELECT coalesce(status_before_offboarding, '-') AS "Value" FROM hr.employees WHERE id = {id}""").SingleAsync()).Value);
            }

            Assert.Equal(["OnboardingInProgress", "Active", "-", "OnboardingInProgress", "Active", "-"], stored);

            // Down: the status gets its old name back and the added column is gone.
            await migrator.MigrateAsync("Slice42CompanyNameSignOff");

            foreach (var id in candidates)
            {
                Assert.Equal("Rejected", (await db.Database.SqlQuery<Row>($"""SELECT status AS "Value" FROM hr.candidates WHERE id = {id}""").SingleAsync()).Value);
            }

            Assert.Empty(await db.Database.SqlQuery<Row>(
                $"""
                SELECT column_name AS "Value" FROM information_schema.columns
                WHERE table_schema = 'hr' AND table_name = 'employees' AND column_name = 'status_before_offboarding'
                """).ToListAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
