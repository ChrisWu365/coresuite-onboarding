using CoreSuite.Modules.Hr;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Steps shared by the tests of the hr migration of slice 39: rows read from the database, a scratch database to migrate.</summary>
internal static class TenantMigrationKit
{
    // Created in this order, so every table's parents exist before it.
    public static readonly string[] Tables =
    [
        "sites", "candidates", "employees", "documents", "contract_templates", "contract_template_versions", "hs_documents",
        "hs_document_versions", "contracts", "contract_signatures", "employee_sites", "hs_acknowledgements", "email_outbox",
        "email_templates", "audit_logs", "candidate_hs_versions", "hs_inductions", "hs_links",
    ];

    /// <summary>
    /// Copies the rows of one tenant of a migrated database into a database still at the last migration before slice 39 (the column
    /// <c>tenant_id</c> is left out), so real data made by the application's own flows becomes "data from before the migration".
    /// Foreign-key triggers are off while it runs (the rows are consistent, but the tables are filled in no fixed order).
    /// </summary>
    public static async Task CopyRowsWithoutTenantAsync(string sourceConnectionString, string tenantId, NpgsqlConnection target)
    {
        await using var source = new NpgsqlConnection(sourceConnectionString);
        await source.OpenAsync();
        await ExecuteAsync(target, "SET session_replication_role = replica");
        foreach (var table in Tables)
        {
            var rows = await ScalarTextAsync(source, $"SELECT coalesce(jsonb_agg(to_jsonb(t) - 'tenant_id'), '[]'::jsonb)::text FROM hr.{table} t WHERE tenant_id = '{tenantId}'");
            await ExecuteAsync(target, $"INSERT INTO hr.{table} SELECT * FROM jsonb_populate_recordset(NULL::hr.{table}, @rows::jsonb)", ("rows", rows));
        }

        await ExecuteAsync(target, "SET session_replication_role = DEFAULT");
    }

    // One row with a value for every NOT NULL column without a default and for every foreign key whose parent row exists,
    // read from the database, so a column added later needs no change here.
    public static async Task InsertRowAsync(NpgsqlConnection connection, string table)
    {
        var references = await ReferencesAsync(connection, table);
        var columns = new List<string>();
        var values = new List<string>();
        await using (var command = new NpgsqlCommand(
            "SELECT column_name, data_type, character_maximum_length, is_nullable = 'NO' AND column_default IS NULL FROM information_schema.columns WHERE table_schema = 'hr' AND table_name = @t", connection))
        {
            command.Parameters.AddWithValue("t", table);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var column = reader.GetString(0);
                // A job has one recipient kind only (ck_email_outbox_one_recipient).
                var reference = table == "email_outbox" && column == "candidate_id" ? null : references.GetValueOrDefault(column);
                if (reference is null && !reader.GetBoolean(3))
                {
                    continue;
                }

                columns.Add(column);
                values.Add(reference ?? ValueOf(reader.GetString(1), reader.IsDBNull(2) ? 0 : reader.GetInt32(2)));
            }
        }

        await using var insert = new NpgsqlCommand($"INSERT INTO hr.{table} ({string.Join(", ", columns)}) VALUES ({string.Join(", ", values)})", connection);
        await insert.ExecuteNonQueryAsync();
    }

    private static string ValueOf(string type, int length) => type switch
    {
        "uuid" => "gen_random_uuid()",
        "text" or "character varying" => "'text'",
        "character" => $"repeat('a', {length})",
        "timestamp with time zone" => "now()",
        "date" => "current_date",
        "boolean" => "true",
        "integer" or "bigint" or "smallint" or "numeric" => "1",
        "jsonb" => "'[]'::jsonb",
        _ => throw new NotSupportedException($"No test value for a column of type {type}."),
    };

    // The single-column foreign keys of a table whose parent table already holds a row (or is the shared lookup): column -> subquery.
    private static async Task<Dictionary<string, string>> ReferencesAsync(NpgsqlConnection connection, string table)
    {
        var result = new Dictionary<string, string>();
        await using var command = new NpgsqlCommand("""
            SELECT a.attname, rc.relname, ra.attname
            FROM pg_constraint c
            JOIN pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = c.conkey[1]
            JOIN pg_class rc ON rc.oid = c.confrelid
            JOIN pg_attribute ra ON ra.attrelid = c.confrelid AND ra.attnum = c.confkey[1]
            WHERE c.contype = 'f' AND c.conrelid = ('hr.' || @t)::regclass AND array_length(c.conkey, 1) = 1 AND c.confrelid <> c.conrelid
            """, connection);
        command.Parameters.AddWithValue("t", table);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result[reader.GetString(0)] = $"(SELECT {reader.GetString(2)} FROM hr.{reader.GetString(1)} LIMIT 1)";
        }

        await reader.CloseAsync();
        foreach (var column in result.Where(pair => pair.Value.Contains("FROM hr.", StringComparison.Ordinal)).Select(pair => pair.Key).ToList())
        {
            // A parent that has no row yet (a table created later in the order) leaves the column NULL.
            var parent = result[column].Split("FROM hr.")[1].Split(' ')[0];
            if (parent != "document_types" && await ScalarAsync(connection, $"SELECT count(*) FROM hr.{parent}") == 0)
            {
                result.Remove(column);
            }
        }

        return result;
    }

    // Columns of later migrations (slice 46, slice 49, slice 63): they do not exist when the rows are first read, so both reads leave them out.
    private const string LaterColumns = "- 'status_before_offboarding' - 'closing_outcome' - 'withdrew_on' - 'withdrew_by' - 'unmet_condition' - 'review_note_encrypted' - 'reason_encrypted'";

    public static async Task<string[]> ReadRowsAsync(NpgsqlConnection connection, string table) =>
        (await StringsAsync(connection, $"SELECT (to_jsonb(t) - 'tenant_id' {LaterColumns})::text FROM hr.{table} t")).Order(StringComparer.Ordinal).ToArray();

    public static async Task<List<string>> StringsAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var result = new List<string>();
        while (await reader.ReadAsync())
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }

    public static async Task<long> ScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    public static async Task<string[]> SchemaOfAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var columns = await StringsAsync(connection,
            "SELECT table_name || '.' || column_name || ' ' || data_type || ' ' || coalesce(character_maximum_length::text, '') || ' ' || is_nullable || ' ' || coalesce(column_default, '') FROM information_schema.columns WHERE table_schema = 'hr'");
        var indexes = await StringsAsync(connection, "SELECT indexdef FROM pg_indexes WHERE schemaname = 'hr'");
        var constraints = await StringsAsync(connection,
            "SELECT conrelid::regclass || ' ' || conname || ' ' || pg_get_constraintdef(oid) FROM pg_constraint WHERE connamespace = 'hr'::regnamespace");
        return columns.Concat(indexes).Concat(constraints).Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>
    /// <see cref="InsertRowAsync"/> leaves three foreign keys NULL, because their parent did not exist yet or is the table itself:
    /// <c>candidates.converted_employee_id</c>, <c>candidates.contract_template_version_id</c> and <c>employees.previous_employee_id</c>.
    /// Call it after every table has a row: it points them at real rows (a second candidate and employee make the rehire), so the
    /// migration must rebuild those foreign keys on values, not on NULLs.
    /// </summary>
    public static async Task LinkRowsAsync(NpgsqlConnection connection)
    {
        await ExecuteAsync(connection, """
            UPDATE hr.candidates SET converted_employee_id = (SELECT id FROM hr.employees LIMIT 1),
                contract_template_version_id = (SELECT id FROM hr.contract_template_versions LIMIT 1)
            """);
        // A rehire: a second employee (of a second candidate, which has no employee of its own yet) continues the first.
        await ExecuteAsync(connection, """
            INSERT INTO hr.candidates
            SELECT (jsonb_populate_record(NULL::hr.candidates, to_jsonb(c) || jsonb_build_object('id', gen_random_uuid(), 'token_hash', 'rehire-token', 'converted_employee_id', NULL))).*
            FROM hr.candidates c LIMIT 1
            """);
        await ExecuteAsync(connection, """
            INSERT INTO hr.employees
            SELECT (jsonb_populate_record(NULL::hr.employees, to_jsonb(e) || jsonb_build_object(
                'id', gen_random_uuid(),
                'candidate_id', (SELECT id FROM hr.candidates WHERE converted_employee_id IS NULL),
                'email_fingerprint', NULL,
                'previous_employee_id', e.id))).*
            FROM hr.employees e WHERE e.previous_employee_id IS NULL LIMIT 1
            """);
        foreach (var column in new[] { "candidates.converted_employee_id", "candidates.contract_template_version_id", "employees.previous_employee_id" })
        {
            var (table, name) = (column.Split('.')[0], column.Split('.')[1]);
            Assert.True(await ScalarAsync(connection, $"SELECT count(*) FROM hr.{table} WHERE {name} IS NOT NULL") > 0, $"{column} is still NULL in every row.");
        }
    }

    public static async Task ExecuteAsync(NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync();
    }

    public static async Task<string> ScalarTextAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return (string)(await command.ExecuteScalarAsync())!;
    }
}

/// <summary>A second database in the API's PostgreSQL container, dropped afterwards.</summary>
internal sealed class ScratchDatabase : IAsyncDisposable
{
    private ScratchDatabase(string connectionString) => ConnectionString = connectionString;

    public string ConnectionString { get; }

    public static Task<ScratchDatabase> CreateAsync(string apiConnection) => Task.FromResult(new ScratchDatabase(
        new NpgsqlConnectionStringBuilder(apiConnection) { Database = $"migration_{Guid.NewGuid():N}" }.ConnectionString));

    // The migrator needs no tenant: it changes the schema, not a tenant's rows.
    public HrDbContext NewContext() => new(
        new AsyncLocalMultiTenantContextAccessor<TenantInfo>(),
        new DbContextOptionsBuilder<HrDbContext>()
            .UseNpgsql(ConnectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema))
            .Options);

    public async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = NewContext();
        await db.Database.EnsureDeletedAsync();
    }
}
