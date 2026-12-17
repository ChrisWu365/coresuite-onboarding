using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>The migration that gives tenants a status (AC-37.1).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantStatusMigrationTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-37.1")]
    public async Task Existing_tenants_become_active_without_an_expiry_and_the_column_keeps_no_default()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(factory.OwnerConnectionString) { Database = $"migration_{Guid.NewGuid():N}" }.ConnectionString;
        var builder = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema));
        builder.UseOpenIddict<Guid>();
        await using var db = new IdentityDbContext(builder.Options);
        var migrator = db.GetService<IMigrator>();
        try
        {
            await migrator.MigrateAsync("AddTenants");
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO identity.tenants (id, name, created_at, updated_at)
                VALUES ('older-tenant', 'Older Company', now(), now())
                """);

            await migrator.MigrateAsync();

            var tenants = await db.Tenants.AsNoTracking().OrderBy(tenant => tenant.Id).ToListAsync();
            Assert.Equal([DefaultTenant.Id, "older-tenant"], tenants.Select(tenant => tenant.Id));
            Assert.All(tenants, tenant =>
            {
                Assert.Equal(TenantStatus.Active, tenant.Status);
                Assert.Null(tenant.ExpiresAt);
            });
            var defaults = await db.Database.SqlQuery<string?>(
                $"""
                SELECT column_default AS "Value" FROM information_schema.columns
                WHERE table_schema = 'identity' AND table_name = 'tenants' AND column_name = 'status'
                """).ToListAsync();
            Assert.Null(Assert.Single(defaults));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
