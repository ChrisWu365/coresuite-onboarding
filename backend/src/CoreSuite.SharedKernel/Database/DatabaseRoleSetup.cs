using Microsoft.Extensions.Configuration;
using Npgsql;

namespace CoreSuite.SharedKernel.Database;

/// <summary>A table on which the application role holds only <paramref name="Rights"/> (a fixed list in SQL, columns included), never a value from outside.</summary>
public sealed record TableRights(string Table, string Rights);

/// <summary>
/// Start-up work on the database roles (Slice 30), done with the owner's connection: refuse an unsafe application role, create the
/// restricted role and set its password (and its three session timeouts, see <c>Timeouts</c>), and grant it the tables of a schema after that schema's migrations. The statements are
/// written by hand (no tenant row is touched), which the source rules allow for this file only.
/// </summary>
public static class DatabaseRoleSetup
{
    /// <summary>
    /// Limits of the application role's sessions, so a stuck lock fails fast (a 503 the user can retry) and no request holds a row for ever.
    /// Fixed values, not configuration. They are role settings, which PostgreSQL applies to sessions opened after the ALTER: this runs
    /// before the application opens its first connection (<c>Program.cs</c>), so its pool holds none from before. The owner's
    /// connection (migrations, which may lock for long) is not touched.
    /// </summary>
    private static readonly (string Name, string Value)[] Timeouts =
    [
        // Longer than the 10 s email send timeout (ResendEmailSender.Timeout), which can run inside a transaction that holds locks:
        // a waiter must outlast one slow send, but not wait for a transaction that is stuck.
        ("lock_timeout", "15s"),
        // No request query runs this long; the Gotenberg conversion (30 s) is an HTTP call, not a statement.
        ("statement_timeout", "30s"),
        // A leaked transaction (a request that never finished) holds its locks until it ends: PostgreSQL ends it after this.
        ("idle_in_transaction_session_timeout", "60s"),
    ];

    /// <summary>Names only the setting: never the role, the password or the connection string.</summary>
    private const string Restricted = DatabaseSettings.DefaultSetting
        + " must name a restricted role (not a superuser, not BYPASSRLS, not the owner of the schemas or tables, and not a member of such a role): "
        + "the owner belongs in " + DatabaseSettings.OwnerSetting + " and is used by start-up only.";

    /// <summary>
    /// Refuses a <c>Default</c> role that would bypass row-level security, before any role is changed (a login is never demoted), then
    /// creates the restricted role or sets its password again. Runs in every environment. Safe to repeat.
    /// </summary>
    public static async Task PrepareAsync(IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        var application = DatabaseSettings.Application(configuration);
        if (string.IsNullOrEmpty(application.Username) || string.IsNullOrEmpty(application.Password))
        {
            throw new InvalidOperationException($"{DatabaseSettings.DefaultSetting} must name the application's role and its password.");
        }

        var owner = new NpgsqlConnectionStringBuilder(DatabaseSettings.OwnerConnectionString(configuration));
        if (string.IsNullOrEmpty(owner.Username))
        {
            throw new InvalidOperationException($"{DatabaseSettings.OwnerSetting} must name the owner's role.");
        }

        await using var connection = await OpenAsync(owner, cancellationToken);
        if (await IsUnsafeAsync(connection, application.Username, owner.Username, cancellationToken))
        {
            throw new InvalidOperationException(Restricted);
        }

        try
        {
            await ApplyRoleAsync(connection, application.Username, application.Password, cancellationToken);
        }
        catch (PostgresException failure)
        {
            // Without the statement: it carries the verifier of the password.
            throw new InvalidOperationException(
                $"The application's database role could not be set up (SQLSTATE {failure.SqlState}: {failure.MessageText}). {DatabaseSettings.OwnerSetting} needs the right to create roles.");
        }
    }

    /// <summary>
    /// Gives the application role the tables and sequences of <paramref name="schema"/> (read and write, but no right on the migration
    /// history, no right to create or alter anything) and the named functions. The tables named in <paramref name="appendOnlyTables"/> lose
    /// update, delete and truncate again; those in <paramref name="noDeleteTables"/> lose delete and truncate; those in
    /// <paramref name="limitedTables"/> keep only the rights named there. Run after the schema's migrations, at every start, so a
    /// table added by a later migration needs no manual SQL.
    /// </summary>
    public static async Task GrantAsync(IConfiguration configuration, string schema, string[] functions, string[]? appendOnlyTables = null, string[]? noDeleteTables = null, TableRights[]? limitedTables = null, CancellationToken cancellationToken = default)
    {
        var role = Quote(DatabaseSettings.Application(configuration).Username);
        var quotedSchema = Quote(schema);
        await using var connection = await OpenAsync(new NpgsqlConnectionStringBuilder(DatabaseSettings.OwnerConnectionString(configuration)), cancellationToken);
        var statements = new List<string>
        {
            $"GRANT USAGE ON SCHEMA {quotedSchema} TO {role}",
            $"GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA {quotedSchema} TO {role}",
            $"REVOKE INSERT, UPDATE, DELETE, TRUNCATE ON TABLE {quotedSchema}.\"__EFMigrationsHistory\" FROM {role}",
            $"GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA {quotedSchema} TO {role}",
        };
        foreach (var table in appendOnlyTables ?? [])
        {
            // Entries that can only be added and read (slice 41, AC-41.12): taken away again after the broad grant at every start.
            statements.Add($"REVOKE UPDATE, DELETE, TRUNCATE ON TABLE {quotedSchema}.{Quote(table)} FROM {role}");
        }

        foreach (var table in noDeleteTables ?? [])
        {
            // Records whose state changes but that nobody may remove (slice 51, AC-51.13).
            statements.Add($"REVOKE DELETE, TRUNCATE ON TABLE {quotedSchema}.{Quote(table)} FROM {role}");
        }

        foreach (var (table, rights) in limitedTables ?? [])
        {
            // Everything goes (with the column rights), then only what is named comes back (slice 60).
            statements.Add($"REVOKE ALL ON TABLE {quotedSchema}.{Quote(table)} FROM {role}");
            statements.Add($"GRANT {rights} ON TABLE {quotedSchema}.{Quote(table)} TO {role}");
        }

        foreach (var function in functions)
        {
            // A restore with --no-privileges gives the function its default EXECUTE for PUBLIC back (and PostgreSQL grants it on every new
            // function), so it is taken away again at every start, then given to the application role alone.
            statements.Add($"REVOKE EXECUTE ON FUNCTION {quotedSchema}.{function} FROM PUBLIC");
            statements.Add($"GRANT EXECUTE ON FUNCTION {quotedSchema}.{function} TO {role}");
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var statement in statements)
        {
            await using var command = new NpgsqlCommand(statement, connection, transaction);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<NpgsqlConnection> OpenAsync(NpgsqlConnectionStringBuilder builder, CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    /// <summary>
    /// True when the role is the owner, a superuser, a role with BYPASSRLS, or a member of any of them or of the owner (it can SET ROLE
    /// to it), or when it owns (or is a member of the owner of) the <c>hr</c> or <c>identity</c> schema or a table in them: each of
    /// them ignores row-level security, or can switch it off or create a table without it.
    /// </summary>
    private static async Task<bool> IsUnsafeAsync(NpgsqlConnection connection, string role, string? owner, CancellationToken cancellationToken)
    {
        if (string.Equals(role, owner, StringComparison.Ordinal))
        {
            return true;
        }

        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_roles r
                WHERE r.rolname = @role AND (r.rolsuper OR r.rolbypassrls OR pg_has_role(r.rolname, @owner, 'member')))
              OR EXISTS (
                SELECT 1 FROM pg_roles r, pg_roles p
                WHERE r.rolname = @role AND (p.rolsuper OR p.rolbypassrls) AND pg_has_role(r.oid, p.oid, 'member'))
              OR EXISTS (
                SELECT 1 FROM pg_roles r, pg_namespace n
                WHERE r.rolname = @role AND n.nspname IN ('hr', 'identity') AND pg_has_role(r.oid, n.nspowner, 'member'))
              OR EXISTS (
                SELECT 1 FROM pg_roles r, pg_class c
                WHERE r.rolname = @role AND c.relkind IN ('r', 'p') AND c.relnamespace IN (SELECT oid FROM pg_namespace WHERE nspname IN ('hr', 'identity'))
                  AND pg_has_role(r.oid, c.relowner, 'member'))
            """, connection);
        command.Parameters.AddWithValue("role", role);
        command.Parameters.AddWithValue("owner", owner ?? string.Empty);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task ApplyRoleAsync(NpgsqlConnection connection, string role, string password, CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var exists = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = @role)", connection, transaction);
        exists.Parameters.AddWithValue("role", role);
        var verb = (bool)(await exists.ExecuteScalarAsync(cancellationToken))! ? "ALTER" : "CREATE";

        // The verifier, not the password, goes into the statement (base64 and punctuation only, so no quote can be in it).
        var statement = $"{verb} ROLE {Quote(role)} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD '{ScramSha256.Verifier(password)}'";
        await ExecuteAsync(connection, transaction, statement, cancellationToken);
        foreach (var (name, value) in Timeouts)
        {
            await ExecuteAsync(connection, transaction, $"ALTER ROLE {Quote(role)} SET {name} = '{value}'", cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Quote(string? identifier) => "\"" + identifier!.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
