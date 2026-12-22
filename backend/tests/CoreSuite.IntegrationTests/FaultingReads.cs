using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Test only: while <see cref="Table"/> is set, a read of that table fails with the PostgreSQL lock timeout error (55P03), as if its row were locked.</summary>
public sealed class FaultingReads : DbCommandInterceptor
{
    /// <summary>The name of a table (for example <c>email_templates</c>); null switches the fault off. Reset it when done.</summary>
    public string? Table { get; set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (Table is { } table && command.CommandText.Contains(table, StringComparison.Ordinal))
        {
            throw new PostgresException("canceling statement due to lock timeout", "ERROR", "ERROR", PostgresErrorCodes.LockNotAvailable);
        }

        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
