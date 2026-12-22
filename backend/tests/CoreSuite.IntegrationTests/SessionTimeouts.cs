using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Test only: while <see cref="LockTimeout"/> or <see cref="StatementTimeout"/> is set, every connection the application opens gets it for its
/// session, so a test sees the 15 s lock timeout or the 30 s statement timeout of the application role (fix/42-lock-timeout) in a second. A
/// session setting is used and not <c>ALTER ROLE</c>: the role setting would reach the parallel collections' tests that share this container,
/// and Npgsql resets a session when its connection returns to the pool, so nothing outlives the test. Each collection has a factory and a
/// container of its own. A lock wait also counts against <c>statement_timeout</c>, so a held lock makes a request exceed it.
/// </summary>
public sealed class SessionTimeouts : DbConnectionInterceptor
{
    /// <summary>A PostgreSQL interval such as <c>1s</c>; null leaves the role's setting alone.</summary>
    public string? LockTimeout { get; set; }

    /// <summary>A PostgreSQL interval such as <c>1s</c>; null leaves the role's setting alone.</summary>
    public string? StatementTimeout { get; set; }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (Statements() is { } sql)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (Statements() is { } sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
    }

    private string? Statements() =>
        (LockTimeout, StatementTimeout) switch
        {
            (null, null) => null,
            var (lockWait, statement) => (lockWait is null ? "" : $"SET lock_timeout = '{lockWait}';")
                + (statement is null ? "" : $"SET statement_timeout = '{statement}';"),
        };
}
