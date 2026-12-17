using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Hr.Tenancy;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Start-up with the owner: on a new database, on an existing one from before this slice, and again (AC-30.8, AC-30.13). Each test runs
/// a host of its own on a database of its own in the shared container.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DatabaseStartupTests(ApiFactory factory)
{
    // The last migration of the hr schema before row-level security: no policy, no function.
    private const string PreviousMigration = "20261216215417_Slice39TenantData";

    private async Task<string> NewDatabaseAsync()
    {
        var name = $"startup_{Guid.NewGuid():N}";
        await using var admin = await factory.OpenOwnerAsync();
        await RowSecurityKit.ExecuteAsync(admin, $"CREATE DATABASE {name}");
        return name;
    }

    private async Task DropAsync(string database)
    {
        NpgsqlConnection.ClearAllPools();
        await using var admin = await factory.OpenOwnerAsync();
        await RowSecurityKit.ExecuteAsync(admin, $"DROP DATABASE IF EXISTS {database} WITH (FORCE)");
    }

    private static WebApplicationFactory<Program> Start(WebApplicationFactory<Program> host)
    {
        using var _ = host.CreateClient();
        return host;
    }

    private async Task AssertRestrictedAsync(string database)
    {
        await using var owner = await factory.OpenOwnerAsync(database);
        Assert.Equal(18, await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM pg_class WHERE relnamespace = 'hr'::regnamespace AND relrowsecurity"));
        Assert.Equal(18, await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM pg_policy WHERE polname = 'tenant_isolation'"));
        await using var app = await factory.OpenAppAsync(CoreSuite.SharedKernel.DefaultTenant.Id, database);
        Assert.Equal(ApiFactory.AppRole, (await TenantMigrationKit.StringsAsync(app, "SELECT current_user")).Single());
        // It reads and writes what the application needs in both schemas, and the policy applies on this database too.
        Assert.True(await RowSecurityKit.CountAsync(app, "SELECT count(*) FROM identity.tenants") >= 1);
        Assert.Equal(1, await RowSecurityKit.ExecuteAsync(app, RowSecurityKit.InsertSite, ("name", $"Site {Guid.NewGuid():N}"), ("tenant", CoreSuite.SharedKernel.DefaultTenant.Id)));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,
            (await RowSecurityKit.RefusedAsync(app, RowSecurityKit.InsertSite, ("name", "x"), ("tenant", "another-tenant"))).SqlState);
    }

    [Fact]
    [Trait("AC", "AC-30.8")]
    public async Task A_new_database_is_set_up_by_the_owner_start_up_can_repeat_and_a_table_added_later_needs_no_manual_SQL()
    {
        var database = await NewDatabaseAsync();
        try
        {
            await using var host = Start(factory.WithDatabase(database));
            await AssertRestrictedAsync(database);

            // Later: a migration (here, the owner) adds a table to hr. The application role cannot use it until the next start grants it.
            await using (var owner = await factory.OpenOwnerAsync(database))
            {
                await RowSecurityKit.ExecuteAsync(owner, "CREATE TABLE hr.added_later (id int PRIMARY KEY)");
            }

            await using (var app = await factory.OpenAppAsync(null, database))
            {
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await RowSecurityKit.RefusedAsync(app, "SELECT * FROM hr.added_later")).SqlState);
            }

            // The start-up again (twice), as a restart would, with no error and nothing duplicated.
            for (var run = 0; run < 2; run++)
            {
                await host.Services.InitializeIdentityModuleAsync();
                await host.Services.InitializeHrModuleAsync();
            }

            await using var after = await factory.OpenAppAsync(null, database);
            Assert.Equal(0, await RowSecurityKit.CountAsync(after, "SELECT count(*) FROM hr.added_later"));
            Assert.Equal(1, await RowSecurityKit.ExecuteAsync(after, "INSERT INTO hr.added_later VALUES (1)"));
            // The history of migrations is read-only for the application, also after another start.
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,
                (await RowSecurityKit.RefusedAsync(after, "DELETE FROM hr.\"__EFMigrationsHistory\"")).SqlState);
            await AssertRestrictedAsync(database);
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    [Trait("AC", "AC-30.13")]
    public async Task An_existing_database_from_before_this_slice_gets_the_policies_and_keeps_its_rows_without_manual_SQL()
    {
        var database = await NewDatabaseAsync();
        try
        {
            // The server as it is today: hr at the previous migration, rows in it, and no policy.
            await using (var old = new HrDbContext(new AsyncLocalMultiTenantContextAccessor<TenantInfo>(),
                new DbContextOptionsBuilder<HrDbContext>().UseNpgsql(factory.OwnerConnectionStringFor(database),
                    npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema)).Options))
            {
                await old.GetService<IMigrator>().MigrateAsync(PreviousMigration);
            }

            await using (var owner = await factory.OpenOwnerAsync(database))
            {
                await RowSecurityKit.ExecuteAsync(owner, RowSecurityKit.InsertSite, ("name", "Before"), ("tenant", CoreSuite.SharedKernel.DefaultTenant.Id));
                Assert.Equal(0, await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM pg_policy"));
            }

            // Before: the application role (it exists in the cluster) has no right on this database's tables.
            await using (var before = await factory.OpenAppAsync(CoreSuite.SharedKernel.DefaultTenant.Id, database))
            {
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await RowSecurityKit.RefusedAsync(before, "SELECT count(*) FROM hr.sites")).SqlState);
            }

            await using var host = Start(factory.WithDatabase(database));

            await AssertRestrictedAsync(database);
            await using var app = await factory.OpenAppAsync(CoreSuite.SharedKernel.DefaultTenant.Id, database);
            Assert.Equal(1, await RowSecurityKit.CountAsync(app, "SELECT count(*) FROM hr.sites WHERE name = 'Before'"));
            // The tables from before are the application's too, and the portal lookup works for the role.
            Assert.Equal(DBNull.Value, await ScalarAsync(app, "SELECT hr.tenant_of_portal_link(repeat('0', 64))"));
        }
        finally
        {
            await DropAsync(database);
        }
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }

    [Fact]
    [Trait("AC", "AC-30.7")]
    public async Task A_start_with_an_unsafe_role_refuses_in_the_development_environment_too()
    {
        var database = await NewDatabaseAsync();
        try
        {
            // The superuser as the application's own connection: the way the server ran before this slice.
            var unsafeHost = factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:Default", factory.OwnerConnectionStringFor(database));
                builder.UseSetting("ConnectionStrings:Owner", factory.OwnerConnectionStringFor(database));
            });
            await using var _ = unsafeHost;
            var refused = Assert.ThrowsAny<Exception>(() => unsafeHost.CreateClient());
            Assert.Contains("ConnectionStrings:Default", (refused.InnerException ?? refused).Message, StringComparison.Ordinal);
            // It stopped before anything was changed.
            await using var owner = await factory.OpenOwnerAsync(database);
            Assert.Equal(0, await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM pg_namespace WHERE nspname = 'hr'"));
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    [Trait("AC", "AC-30.9")]
    public async Task A_portal_link_finds_its_tenant_without_one_and_the_lookup_gives_nothing_else()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var links = factory.Services.GetRequiredService<PortalLinkTenants>();

        Assert.Equal(a.TenantId, await links.FindAsync(a.CandidateToken, CancellationToken.None));
        Assert.Equal(b.TenantId, await links.FindAsync(b.CandidateToken, CancellationToken.None));
        // Fresh H&S links: other tests of the shared scenario may have replaced the ones it was built with.
        Assert.Equal(a.TenantId, await links.FindAsync(await HsPortalKit.LinkTokenAsync(a.Admin, a.EmployeeId), CancellationToken.None));
        Assert.Equal(b.TenantId, await links.FindAsync(await HsPortalKit.LinkTokenAsync(b.Admin, b.EmployeeId), CancellationToken.None));
        Assert.Equal(PortalLinkTenants.UnknownLinkTenantId, await links.FindAsync("not-a-token", CancellationToken.None));

        await using var owner = await factory.OpenOwnerAsync();
        // The lookup is the one door: a definer function pinned to a safe search path, which the public cannot call, the application role can.
        Assert.Equal(1, await RowSecurityKit.CountAsync(owner, """
            SELECT count(*) FROM pg_proc WHERE proname = 'tenant_of_portal_link' AND pronamespace = 'hr'::regnamespace AND prosecdef
              AND proconfig::text LIKE '%search_path=pg_catalog, pg_temp%'
              AND NOT has_function_privilege('public', oid, 'EXECUTE') AND has_function_privilege(@r, oid, 'EXECUTE')
            """, ("r", ApiFactory.AppRole)));
        // Without a tenant the application role sees no candidate rows, only the tenant id the function returns.
        await using var app = await factory.OpenAppAsync(null);
        Assert.Equal(0, await RowSecurityKit.CountAsync(app, "SELECT count(*) FROM hr.candidates"));
        Assert.Equal(0, await RowSecurityKit.CountAsync(app, "SELECT count(*) FROM hr.hs_links"));
    }
}
