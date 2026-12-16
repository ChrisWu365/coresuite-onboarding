using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Migrations;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>The migration that makes the existing business the first tenant (AC-29.5).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantMigrationTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-29.5")]
    public void The_migration_writes_the_tenant_id_name_and_role_as_literals_that_match_the_constants()
    {
        // An applied migration must not change when a constant is renamed, and the hr migration of slice 39 relies on this id.
        var sql = string.Join('\n', new AddTenants().UpOperations.OfType<SqlOperation>().Select(operation => operation.Sql));

        Assert.Equal("0197f3a0-0000-7000-8000-000000000001", DefaultTenant.Id);
        Assert.Contains("'0197f3a0-0000-7000-8000-000000000001'", sql, StringComparison.Ordinal);
        Assert.Contains("'A Company'", sql, StringComparison.Ordinal);
        Assert.Contains("'Admin'", sql, StringComparison.Ordinal);
        Assert.Equal("A Company", DefaultTenant.Name);
        Assert.Equal("Admin", AdminControllerBase.RoleName);
    }

    [Fact]
    [Trait("AC", "AC-29.5")]
    public async Task Migrating_a_database_with_existing_users_makes_every_admin_and_nobody_else_a_member()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"))
        {
            Database = $"migration_{Guid.NewGuid():N}",
        }.ConnectionString;
        var builder = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema));
        builder.UseOpenIddict<Guid>();
        await using var db = new IdentityDbContext(builder.Options);
        var migrator = db.GetService<IMigrator>();
        try
        {
            await migrator.MigrateAsync("InitialIdentity");
            Guid adminRole = Guid.NewGuid(), otherRole = Guid.NewGuid(), adminOne = Guid.NewGuid(), adminTwo = Guid.NewGuid(),
                staff = Guid.NewGuid(), nobody = Guid.NewGuid();
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO identity."AspNetRoles" ("Id", "Name", "NormalizedName") VALUES ({adminRole}, 'Admin', 'ADMIN'), ({otherRole}, 'Staff', 'STAFF');
                INSERT INTO identity."AspNetUsers" ("Id", "UserName", "NormalizedUserName", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                VALUES ({adminOne}, 'one', 'ONE', true, false, false, true, 0), ({adminTwo}, 'two', 'TWO', true, false, false, true, 0),
                       ({staff}, 'staff', 'STAFF', true, false, false, true, 0), ({nobody}, 'nobody', 'NOBODY', true, false, false, true, 0);
                INSERT INTO identity."AspNetUserRoles" ("UserId", "RoleId")
                VALUES ({adminOne}, {adminRole}), ({adminTwo}, {adminRole}), ({adminTwo}, {otherRole}), ({staff}, {otherRole});
                """);

            await migrator.MigrateAsync();

            var tenant = await db.Tenants.SingleAsync();
            Assert.Equal(DefaultTenant.Id, tenant.Id);
            Assert.Equal("A Company", tenant.Name);
            var members = await db.TenantMembers.Select(member => member.UserId).ToListAsync();
            Assert.Equal(new[] { adminOne, adminTwo }.Order(), members.Order());
            Assert.All(await db.TenantMembers.ToListAsync(), member => Assert.Equal(DefaultTenant.Id, member.TenantId));
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
