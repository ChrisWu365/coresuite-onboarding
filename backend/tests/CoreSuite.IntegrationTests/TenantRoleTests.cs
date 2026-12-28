using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 31: every tenant has the three system roles (AC-31.1), they never change (AC-31.2), and a role belongs to its member's tenant.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantRoleTests(ApiFactory factory)
{
    private async Task<List<TenantRole>> RolesOfAsync(string tenantId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().TenantRoles.AsNoTracking()
            .Where(role => role.TenantId == tenantId).OrderBy(role => role.Name).ToListAsync();
    }

    [Fact]
    [Trait("AC", "AC-31.1")]
    public async Task A_new_tenant_gets_the_three_system_roles_and_so_does_the_default_tenant()
    {
        var created = await RolesOfAsync(await factory.CreateTenantAsync());
        // Every test shares the default tenant and some give it custom roles (slice 35), so only its system roles are compared; the new tenant must hold nothing else.
        var seeded = (await RolesOfAsync(DefaultTenant.Id)).Where(role => role.SystemKey is not null).ToList();

        foreach (var roles in new[] { created, seeded })
        {
            Assert.Equal(["Admin", "Member", "Owner"], roles.Select(role => role.Name));
            Assert.Equal(["Admin", "Member", "Owner"], roles.Select(role => role.SystemKey.ToString()));
        }
    }

    [Fact]
    [Trait("AC", "AC-31.2")]
    public async Task A_save_that_changes_or_deletes_a_system_role_is_refused_and_the_row_stays_as_it_was()
    {
        var tenant = await factory.CreateTenantAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var role = await db.TenantRoles.SingleAsync(row => row.TenantId == tenant && row.SystemKey == SystemRole.Admin);

        db.Entry(role).Property(row => row.Name).CurrentValue = "Boss";
        var renamed = await Assert.ThrowsAsync<DomainException>(() => db.SaveChangesAsync());
        Assert.Equal(IdentityDbContext.SystemRoleLocked, renamed.Error);
        db.Entry(role).State = EntityState.Unchanged;

        db.TenantRoles.Remove(role);
        var deleted = await Assert.ThrowsAsync<DomainException>(() => db.SaveChangesAsync());
        Assert.Equal("system_role_locked", deleted.Error.Code);

        Assert.Equal(["Admin", "Member", "Owner"], (await RolesOfAsync(tenant)).Select(row => row.Name));
    }

    [Fact]
    [Trait("AC", "AC-31.2")]
    public async Task The_synchronous_save_refuses_a_changed_or_deleted_system_role_too()
    {
        var tenant = await factory.CreateTenantAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var role = await db.TenantRoles.SingleAsync(row => row.TenantId == tenant && row.SystemKey == SystemRole.Member);

        db.Entry(role).Property(row => row.Name).CurrentValue = "Guest";
        var renamed = Assert.Throws<DomainException>(() => db.SaveChanges());
        Assert.Equal(IdentityDbContext.SystemRoleLocked, renamed.Error);
        db.Entry(role).State = EntityState.Unchanged;

        db.TenantRoles.Remove(role);
        var deleted = Assert.Throws<DomainException>(() => db.SaveChanges());
        Assert.Equal("system_role_locked", deleted.Error.Code);

        Assert.Equal(["Admin", "Member", "Owner"], (await RolesOfAsync(tenant)).Select(row => row.Name));
    }

    [Fact]
    [Trait("AC", "AC-31.1")]
    public async Task The_database_refuses_a_membership_whose_role_belongs_to_another_tenant()
    {
        var (a, b) = (await factory.CreateTenantAsync(), await factory.CreateTenantAsync());
        var user = await factory.CreateUserAsync();
        var foreignRole = (await RolesOfAsync(b)).Single(role => role.SystemKey == SystemRole.Owner);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        db.TenantMembers.Add(new TenantMember { TenantId = a, UserId = user.Id, RoleId = foreignRole.Id, CreatedAt = DateTimeOffset.UtcNow });

        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(refused.InnerException).SqlState);
    }

    [Theory]
    [Trait("AC", "AC-35.9")]
    [InlineData("INSERT INTO identity.tenant_roles (id, tenant_id, name, permissions) VALUES (gen_random_uuid(), 'TENANT', 'Payroll', ARRAY['pay.read'])")]
    [InlineData("""
        INSERT INTO identity.tenant_invitations (id, tenant_id, email, normalized_email, role_id, token_hash, status, expires_at, invited_by, created_at, created_by, updated_at, updated_by)
        VALUES (gen_random_uuid(), 'TENANT', 'old@coresuite.test', 'OLD@CORESUITE.TEST', NULL, 'hash', 'Revoked', now(), gen_random_uuid(), now(), 'test', now(), 'test')
        """)]
    public async Task Rolling_custom_roles_back_works_on_unused_data_and_stops_before_changing_anything_once_they_are_used(string use)
    {
        // Both ends are named, so a later Identity migration does not change what this test rolls back.
        const string Before = "Slice42PlatformInvitations";
        const string Target = "Slice35CustomRoles";
        var connectionString = new NpgsqlConnectionStringBuilder(factory.OwnerConnectionString) { Database = $"migration_{Guid.NewGuid():N}" }.ConnectionString;
        var builder = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema));
        builder.UseOpenIddict<Guid>();
        await using var db = new IdentityDbContext(builder.Options);
        var migrator = db.GetService<IMigrator>();
        try
        {
            await migrator.MigrateAsync(Target);
            await migrator.MigrateAsync(Before);
            Assert.EndsWith(Before, (await db.Database.GetAppliedMigrationsAsync()).Last(), StringComparison.Ordinal);
            await migrator.MigrateAsync(Target);
            await db.Database.ExecuteSqlRawAsync(use.Replace("TENANT", DefaultTenant.Id, StringComparison.Ordinal));

            var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(Before));

            Assert.Contains("Cannot roll back Slice35CustomRoles", refused.MessageText, StringComparison.Ordinal);
            Assert.EndsWith(Target, (await db.Database.GetAppliedMigrationsAsync()).Last(), StringComparison.Ordinal);
            var schema = await db.Database.SqlQuery<string>(
                $"""
                SELECT column_name || ':' || is_nullable AS "Value" FROM information_schema.columns
                WHERE table_schema = 'identity' AND (table_name, column_name) IN (('tenant_roles', 'permissions'), ('tenant_roles', 'system_key'), ('tenant_invitations', 'role_id'))
                UNION ALL SELECT conname::text FROM pg_constraint WHERE conname IN ('ck_tenant_roles_system_permissions', 'ck_tenant_invitations_pending_role')
                UNION ALL SELECT 'lower' FROM pg_indexes WHERE indexname = 'ux_tenant_roles_tenant_id_name' AND indexdef LIKE '%lower(%'
                """).ToListAsync();
            Assert.Equal(
                ["ck_tenant_invitations_pending_role", "ck_tenant_roles_system_permissions", "lower", "permissions:NO", "role_id:YES", "system_key:YES"],
                schema.Order(StringComparer.Ordinal));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    [Trait("AC", "AC-31.1")]
    public async Task The_migration_gives_every_existing_tenant_its_roles_and_makes_every_existing_member_an_Owner()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(factory.OwnerConnectionString) { Database = $"migration_{Guid.NewGuid():N}" }.ConnectionString;
        var builder = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema));
        builder.UseOpenIddict<Guid>();
        await using var db = new IdentityDbContext(builder.Options);
        var migrator = db.GetService<IMigrator>();
        try
        {
            // The schema before roles: the default tenant exists, two more users and a second tenant are added, three memberships.
            await migrator.MigrateAsync("AddTenantStatus");
            Guid one = Guid.NewGuid(), two = Guid.NewGuid();
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO identity."AspNetUsers" ("Id", "UserName", "NormalizedUserName", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
                VALUES ({one}, 'one', 'ONE', true, false, false, true, 0), ({two}, 'two', 'TWO', true, false, false, true, 0);
                INSERT INTO identity.tenants (id, name, status, created_at, updated_at) VALUES ('older-tenant', 'Older Company', 'Active', now(), now());
                INSERT INTO identity.tenant_members (tenant_id, user_id, created_at)
                VALUES ({DefaultTenant.Id}, {one}, now()), ('older-tenant', {one}, now()), ('older-tenant', {two}, now());
                """);

            await migrator.MigrateAsync();

            var roles = await db.TenantRoles.AsNoTracking().ToListAsync();
            foreach (var tenant in new[] { DefaultTenant.Id, "older-tenant" })
            {
                Assert.Equal(["Admin", "Member", "Owner"], roles.Where(role => role.TenantId == tenant).Select(role => role.Name).Order());
                Assert.Equal(["Admin", "Member", "Owner"], roles.Where(role => role.TenantId == tenant).Select(role => role.SystemKey.ToString()).Order());
            }

            var members = await db.TenantMembers.AsNoTracking().ToListAsync();
            Assert.Equal(3, members.Count);
            Assert.All(members, member =>
            {
                var role = Assert.Single(roles, row => row.Id == member.RoleId);
                Assert.Equal(member.TenantId, role.TenantId);
                Assert.Equal(SystemRole.Owner, role.SystemKey);
            });
            var nullable = await db.Database.SqlQuery<string>(
                $"""
                SELECT is_nullable AS "Value" FROM information_schema.columns
                WHERE table_schema = 'identity' AND table_name = 'tenant_members' AND column_name = 'role_id'
                """).SingleAsync();
            Assert.Equal("NO", nullable);
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
