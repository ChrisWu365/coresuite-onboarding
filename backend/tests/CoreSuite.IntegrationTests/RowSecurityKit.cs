using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Raw database connections for the row-level security tests (Slice 30): the restricted application role, which is what the
/// application itself uses, and the owner, for what must be seen across tenants. Neither is pooled, so a setting made on one
/// never reaches the application's own connections.
/// </summary>
internal static class RowSecurityKit
{
    /// <summary>Tables of <c>hr</c> that belong to no tenant and have no policy.</summary>
    public static readonly string[] SharedTables = ["document_types", "__EFMigrationsHistory"];

    /// <summary>The application role's connection; <paramref name="tenantId"/> is set on it as the application does, and left unset when null.</summary>
    public static async Task<NpgsqlConnection> OpenAppAsync(this ApiFactory factory, string? tenantId, string? database = null)
    {
        var connection = await OpenAsync(factory.AppConnectionString(database));
        if (tenantId is not null)
        {
            await ExecuteAsync(connection, "SELECT set_config('app.tenant_id', @t, false), set_config('app.site_access', 'all', false)", ("t", tenantId));
        }

        return connection;
    }

    public static Task<NpgsqlConnection> OpenOwnerAsync(this ApiFactory factory, string? database = null) => OpenAsync(factory.OwnerConnectionStringFor(database));

    private static async Task<NpgsqlConnection> OpenAsync(string connectionString)
    {
        var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    /// <summary>Every table of <c>hr</c> read from the database, the shared ones left out: the tables that must be isolated.</summary>
    public static async Task<List<string>> TenantTablesAsync(NpgsqlConnection connection)
    {
        var tables = await TenantMigrationKit.StringsAsync(connection,
            "SELECT c.relname FROM pg_class c WHERE c.relnamespace = 'hr'::regnamespace AND c.relkind = 'r' ORDER BY 1");
        return [.. tables.Where(table => !SharedTables.Contains(table))];
    }

    public static async Task<long> CountAsync(NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = Command(connection, sql, parameters);
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    public static async Task<int> ExecuteAsync(NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = Command(connection, sql, parameters);
        return await command.ExecuteNonQueryAsync();
    }

    /// <summary>Runs the statement and returns the error PostgreSQL raised; fails when it succeeds.</summary>
    public static async Task<PostgresException> RefusedAsync(NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        try
        {
            await ExecuteAsync(connection, sql, parameters);
        }
        catch (PostgresException refused)
        {
            return refused;
        }

        throw Xunit.Sdk.FailException.ForFailure($"The statement was not refused: {sql}");
    }

    public static string InsertSite => """
        INSERT INTO hr.sites (id, name, address, is_active, created_at, updated_at, tenant_id)
        VALUES (gen_random_uuid(), @name, '', true, now(), now(), @tenant)
        """;

    private static NpgsqlCommand Command(NpgsqlConnection connection, string sql, (string Name, object Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }
}

/// <summary>Set-up and checks that must see rows of every tenant at once, which the application's own role cannot.</summary>
internal static class OwnerQueryKit
{
    /// <summary>
    /// Runs <paramref name="query"/> in a context on the owner's connection (the owner ignores row-level security), for test set-up and
    /// for expected values; never for the thing under test.
    /// </summary>
    public static async Task<T> OwnerQueryAsync<T>(this ApiFactory factory, Func<CoreSuite.Modules.Hr.HrDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.OwnerTenantDb());
    }
}
