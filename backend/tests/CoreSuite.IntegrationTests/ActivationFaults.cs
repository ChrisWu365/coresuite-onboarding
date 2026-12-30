using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Test only: lets a test run something (wait, throw, cancel) before a statement or around a COMMIT of the HR context.
/// Every hook is null unless a test sets it; a test resets them with <see cref="Reset"/>.
/// </summary>
public sealed class ActivationFaults : DbCommandInterceptor, IDbTransactionInterceptor
{
    public Func<string, Task>? BeforeCommand { get; set; }

    public Func<Task>? BeforeCommit { get; set; }

    public Func<Task>? AfterCommit { get; set; }

    /// <summary>The database process of the connection whose COMMIT was last about to be sent.</summary>
    public int CommittingBackend { get; private set; }

    public void Reset() => (BeforeCommand, BeforeCommit, AfterCommit) = (null, null, null);

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        await RunAsync(command);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await RunAsync(command);
        return result;
    }

    public async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        CommittingBackend = (transaction.Connection as NpgsqlConnection)?.ProcessID ?? 0;
        if (BeforeCommit is { } hook)
        {
            await hook();
        }

        return result;
    }

    public async Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (AfterCommit is { } hook)
        {
            await hook();
        }
    }

    private Task RunAsync(DbCommand command) => BeforeCommand is { } hook ? hook(command.CommandText) : Task.CompletedTask;
}
