using CoreSuite.Modules.Hr;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Candidate rows written before ciphertexts were bound to their row can no longer be decrypted; a single one
/// would make the candidate list fail. The migration that ships the new format removes them.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class MigrationDataCleanupTests(ApiFactory factory)
{
    [Fact]
    public async Task AddDocumentOwners_removes_earlier_candidates_and_their_audit_rows_and_nothing_else()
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
            await migrator.MigrateAsync("AddCandidates");
            var candidateId = Guid.NewGuid();
            var siteId = Guid.NewGuid();
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO hr.candidates (id, full_name, position_title, email, status, token_hash, token_expires_at, created_at, updated_at)
                VALUES ({candidateId}, 'Jane Doe', 'Site Manager', 'ciphertext-without-associated-data', 'Draft', {new string('a', 64)}, now(), now(), now());
                INSERT INTO hr.audit_logs (id, entity_type, entity_id, action, to_status, actor, occurred_at)
                VALUES ({Guid.NewGuid()}, 'Candidate', {candidateId}, 'Created', 'Draft', 'admin', now()),
                       ({Guid.NewGuid()}, 'Site', {siteId}, 'Created', NULL, 'admin', now());
                """);

            await migrator.MigrateAsync();

            Assert.Equal(0, await CountAsync(db, "SELECT count(*)::int AS \"Value\" FROM hr.candidates"));
            Assert.Equal(0, await CountAsync(db, "SELECT count(*)::int AS \"Value\" FROM hr.audit_logs WHERE entity_type = 'Candidate'"));
            // History of other entities and the seeded lookup rows are not touched.
            Assert.Equal(1, await CountAsync(db, "SELECT count(*)::int AS \"Value\" FROM hr.audit_logs"));
            Assert.Equal(10, await CountAsync(db, "SELECT count(*)::int AS \"Value\" FROM hr.document_types"));
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static Task<int> CountAsync(HrDbContext db, string sql) => db.Database.SqlQueryRaw<int>(sql).SingleAsync();
}
