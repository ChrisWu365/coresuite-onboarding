using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Identity;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>The role the application runs as, and the connections start-up leaves behind (AC-30.6, AC-30.11, AC-30.18).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DatabaseRoleTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-30.6")]
    public async Task The_application_role_is_no_superuser_owns_nothing_bypasses_nothing_and_cannot_change_the_schema()
    {
        await using var owner = await factory.OpenOwnerAsync();
        var flags = await TenantMigrationKit.StringsAsync(owner, $"""
            SELECT concat_ws(',', rolcanlogin, rolsuper, rolbypassrls, rolcreatedb, rolcreaterole, rolreplication,
                pg_has_role(oid, (SELECT oid FROM pg_roles WHERE rolname = current_user), 'member'))
            FROM pg_roles WHERE rolname = '{ApiFactory.AppRole}'
            """);
        // (t = true) Can log in; superuser, BYPASSRLS, CREATEDB, CREATEROLE, REPLICATION, and membership of the owner: all no.
        Assert.Equal(["t,f,f,f,f,f,f"], flags);
        Assert.Equal(0, await RowSecurityKit.CountAsync(owner, $"SELECT count(*) FROM pg_class WHERE relowner = (SELECT oid FROM pg_roles WHERE rolname = '{ApiFactory.AppRole}')"));
        Assert.Equal(0, await RowSecurityKit.CountAsync(owner, $"SELECT count(*) FROM pg_namespace WHERE nspowner = (SELECT oid FROM pg_roles WHERE rolname = '{ApiFactory.AppRole}')"));

        await using var app = await factory.OpenAppAsync(null);
        foreach (var statement in new[]
                 {
                     "CREATE TABLE hr.rls_scratch (id int)", "CREATE TABLE public.rls_scratch (id int)", "ALTER TABLE hr.sites ADD COLUMN rls_scratch int",
                     "DROP TABLE hr.sites", "TRUNCATE hr.sites", "ALTER TABLE hr.sites DISABLE ROW LEVEL SECURITY", "DROP POLICY tenant_isolation ON hr.sites",
                     "CREATE SCHEMA rls_scratch", "SET ROLE postgres", "INSERT INTO hr.\"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ('x', 'y')",
                     "DELETE FROM identity.\"__EFMigrationsHistory\"",
                 })
        {
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await RowSecurityKit.RefusedAsync(app, statement)).SqlState);
        }
    }

    [Fact]
    [Trait("AC", "AC-30.11")]
    public async Task The_application_runs_as_the_restricted_role_in_both_of_its_databases_contexts()
    {
        using var scope = factory.Services.CreateScope();
        var hr = await scope.TenantDb().Database.SqlQueryRaw<string>("SELECT current_user AS \"Value\"").SingleAsync();
        var identity = await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.SqlQueryRaw<string>("SELECT current_user AS \"Value\"").SingleAsync();

        Assert.Equal([ApiFactory.AppRole, ApiFactory.AppRole], [hr, identity]);
    }

    [Fact]
    [Trait("AC", "AC-30.18")]
    public async Task After_start_up_the_application_has_no_open_connection_as_the_owner()
    {
        // A start-up again, as the next boot would, then a look at what is left open.
        await factory.Services.InitializeIdentityModuleAsync();
        await factory.Services.InitializeHrModuleAsync();
        await using var owner = await factory.OpenOwnerAsync();

        // Start-up's connections carry their own application name, so the test's own owner connections are not counted.
        var startup = await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM pg_stat_activity WHERE application_name = @n AND pid <> pg_backend_pid()", ("n", CoreSuite.SharedKernel.Database.DatabaseSettings.StartupApplicationName));
        Assert.Equal(0, startup);
    }

    [Fact]
    [Trait("AC", "AC-32.12")]
    public async Task The_application_role_may_add_to_the_account_history_but_not_change_or_delete_it()
    {
        await using var app = await factory.OpenAppAsync(null);
        var id = Guid.NewGuid();
        await RowSecurityKit.ExecuteAsync(app, "INSERT INTO identity.audit_logs (id, user_id, action, occurred_at) VALUES (@id, @user, 'PasswordChanged', now())", ("id", id), ("user", Guid.NewGuid()));

        // Append-only: the right itself is refused, before any row is looked at.
        foreach (var statement in new[] { "UPDATE identity.audit_logs SET action = action", "DELETE FROM identity.audit_logs", "TRUNCATE identity.audit_logs" })
        {
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await RowSecurityKit.RefusedAsync(app, statement)).SqlState);
        }

        await using var owner = await factory.OpenOwnerAsync();
        Assert.Equal(1, await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM identity.audit_logs WHERE id = @id", ("id", id)));
        await RowSecurityKit.ExecuteAsync(owner, "DELETE FROM identity.audit_logs WHERE id = @id", ("id", id));
    }
}
