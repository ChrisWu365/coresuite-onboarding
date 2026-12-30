using Npgsql;
using Testcontainers.PostgreSql;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// A backup restored on a new server (AC-30.15, AC-30.16), with the commands of <c>deploy/backup.sh</c> and <c>deploy/restore.sh</c>:
/// <c>pg_dump --format=custom</c> by the owner, then <c>pg_restore --exit-on-error --no-privileges</c> into a database of a NEW
/// PostgreSQL container, where the application role does not exist. (The scripts pipe the dump through the container's stdin and
/// stdout; the tests copy it as a file because the container API cannot carry binary output. The flags are the same.)
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class BackupRestoreTests(ApiFactory factory)
{
    private const string DumpPath = "/tmp/slice30.dump";

    private const string PortalFunction = "hr.tenant_of_portal_link(character)";

    private static NpgsqlConnectionStringBuilder On(PostgreSqlContainer server, string database) =>
        new(server.GetConnectionString()) { Database = database, Pooling = false };

    /// <summary>Rows per (table, tenant) of every tenant table, read as the owner, who sees all tenants.</summary>
    private static async Task<Dictionary<string, long>> CountsAsync(string connectionString)
    {
        var counts = new Dictionary<string, long>();
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        foreach (var table in await RowSecurityKit.TenantTablesAsync(connection))
        {
            await using var command = new NpgsqlCommand($"SELECT tenant_id, count(*) FROM hr.\"{table}\" GROUP BY tenant_id", connection);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                counts[$"{table}/{reader.GetString(0)}"] = reader.GetInt64(1);
            }
        }

        return counts;
    }

    private static async Task CreateDatabaseAsync(PostgreSqlContainer server, string name)
    {
        await using var admin = new NpgsqlConnection(On(server, "postgres").ConnectionString);
        await admin.OpenAsync();
        await RowSecurityKit.ExecuteAsync(admin, $"CREATE DATABASE {name}");
    }

    private static async Task<bool> PublicMayRunPortalFunctionAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        return await RowSecurityKit.CountAsync(connection, $"SELECT CASE WHEN has_function_privilege('public', '{PortalFunction}', 'EXECUTE') THEN 1 ELSE 0 END") == 1;
    }

    [Fact]
    [Trait("AC", "AC-30.15")]
    [Trait("AC", "AC-30.16")]
    public async Task A_backup_restores_on_a_new_server_with_every_tenants_rows_and_the_application_starts_restricted()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var owner = new NpgsqlConnectionStringBuilder(factory.OwnerConnectionString).Username!;

        // backup.sh: pg_dump -U <owner> -d <database> --format=custom
        var source = await CountsAsync(factory.OwnerConnectionString);
        var dumped = await factory.ExecAsync("pg_dump", "-U", owner, "-d", "postgres", "--format=custom", "-f", DumpPath);
        Assert.True(dumped.ExitCode == 0, dumped.Stderr);
        var dump = await factory.ReadFileAsync(DumpPath);
        // The backup holds rows of both tenants, in every kind of table the scenario fills.
        Assert.Contains(source.Keys, key => key == $"employees/{a.TenantId}");
        Assert.Contains(source.Keys, key => key == $"employees/{b.TenantId}");

        await using var server = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await server.StartAsync();
        await server.CopyAsync(dump, DumpPath);
        await CreateDatabaseAsync(server, "restore_with_grants");
        await CreateDatabaseAsync(server, "restore_target");

        // Without --no-privileges the dump's GRANT to the application role stops the restore: that is why the flag exists.
        var withGrants = await server.ExecAsync(["pg_restore", "-U", owner, "-d", "restore_with_grants", "--exit-on-error", DumpPath]);
        Assert.NotEqual(0, withGrants.ExitCode);
        Assert.Contains($"role \"{ApiFactory.AppRole}\" does not exist", withGrants.Stderr, StringComparison.Ordinal);

        // restore.sh: pg_restore -U <owner> -d <new database> --exit-on-error --no-privileges
        var restored = await server.ExecAsync(["pg_restore", "-U", owner, "-d", "restore_target", "--exit-on-error", "--no-privileges", DumpPath]);
        Assert.True(restored.ExitCode == 0, restored.Stderr);
        var ownerConnection = On(server, "restore_target").ConnectionString;
        Assert.Equal(source, await CountsAsync(ownerConnection));
        // The flag also drops the dump's REVOKE: until the application starts, PUBLIC may run the portal function again.
        Assert.True(await PublicMayRunPortalFunctionAsync(ownerConnection));

        var appConnection = new NpgsqlConnectionStringBuilder(On(server, "restore_target").ConnectionString) { Username = ApiFactory.AppRole, Password = factory.AppPassword };
        await using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Default", appConnection.ConnectionString);
            builder.UseSetting("ConnectionStrings:Owner", ownerConnection);
        });
        using (host.CreateClient())
        {
            await AssertRestrictedAsync(ownerConnection, appConnection.ConnectionString, source, a.TenantId, b.TenantId);
        }
    }

    private static async Task AssertRestrictedAsync(string ownerConnection, string appConnection, Dictionary<string, long> source, params string[] tenants)
    {
        await using var owner = new NpgsqlConnection(ownerConnection);
        await owner.OpenAsync();
        // All 21 tenant tables have row-level security and the policy, and the application role is a plain one.
        Assert.Equal(21, await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM pg_class WHERE relnamespace = 'hr'::regnamespace AND relrowsecurity"));
        Assert.Equal(21, await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM pg_policy WHERE polname = 'tenant_isolation'"));
        Assert.Equal(1, await RowSecurityKit.CountAsync(owner,
            "SELECT count(*) FROM pg_roles WHERE rolname = @r AND NOT rolsuper AND NOT rolbypassrls", ("r", ApiFactory.AppRole)));
        // The start-up took the default EXECUTE away from PUBLIC again; the application role keeps it.
        Assert.False(await PublicMayRunPortalFunctionAsync(ownerConnection));
        Assert.Equal(1, await RowSecurityKit.CountAsync(owner, $"SELECT CASE WHEN has_function_privilege(@r, '{PortalFunction}', 'EXECUTE') THEN 1 ELSE 0 END", ("r", ApiFactory.AppRole)));
        // AC-60.17: nor may PUBLIC run any other function, the ones that delete a company included, and their trigger came back.
        Assert.Equal(0, await RowSecurityKit.CountAsync(owner,
            "SELECT count(*) FROM pg_proc WHERE pronamespace IN ('hr'::regnamespace, 'identity'::regnamespace) AND has_function_privilege('public', oid, 'EXECUTE')"));
        Assert.Equal(1, await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM pg_trigger WHERE tgname = 'tenant_deletions_guard' AND tgenabled = 'O'"));
        var tables = await RowSecurityKit.TenantTablesAsync(owner);

        foreach (var tenant in tenants)
        {
            await using var app = new NpgsqlConnection(appConnection);
            await app.OpenAsync();
            Assert.Equal(ApiFactory.AppRole, (await TenantMigrationKit.StringsAsync(app, "SELECT current_user")).Single());
            await RowSecurityKit.ExecuteAsync(app, "SELECT set_config('app.tenant_id', @t, false), set_config('app.site_access', 'all', false)", ("t", tenant));
            foreach (var table in tables)
            {
                // The role sees this tenant's rows of the table, all of them and no other tenant's.
                Assert.Equal(source.GetValueOrDefault($"{table}/{tenant}"), await RowSecurityKit.CountAsync(app, $"SELECT count(*) FROM hr.\"{table}\""));
                Assert.Equal(0, await RowSecurityKit.CountAsync(app, $"SELECT count(*) FROM hr.\"{table}\" WHERE tenant_id <> @t", ("t", tenant)));
            }
        }

        await using var noTenant = new NpgsqlConnection(appConnection);
        await noTenant.OpenAsync();
        Assert.Equal(0, await RowSecurityKit.CountAsync(noTenant, "SELECT count(*) FROM hr.employees"));
    }
}
