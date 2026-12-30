using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 59: a newer text cancels the older request, and its query stops in the database.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class SearchCancellationTests(ApiFactory factory)
{
    // Well under the application's lock_timeout of 15 s, which would end the statement by itself.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    [Fact]
    [Trait("AC", "AC-59.10")]
    [Trait("AC", "AC-59.11")]
    public async Task A_cancelled_search_stops_its_statement_and_logs_no_failure_and_no_text()
    {
        var (_, client) = await factory.NewListTenantAsync();
        var text = $"Cancelled{Guid.NewGuid():N}";
        await using var owner = new NpgsqlConnection(factory.OwnerConnectionString);
        await owner.OpenAsync();
        using var capture = factory.Logs.Start();
        await using var transaction = await owner.BeginTransactionAsync();
        try
        {
            await using (var held = new NpgsqlCommand("LOCK TABLE hr.employees IN ACCESS EXCLUSIVE MODE", owner, transaction))
            {
                await held.ExecuteNonQueryAsync();
            }

            using var cancel = new CancellationTokenSource();
            using var end = new RequestEnd();
            using var message = end.Get(SearchKit.UrlFor(text));
            var request = client.SendAsync(message, cancel.Token);
            await UntilAsync(async () => await WaitingAsync() == 1 || request.IsCompleted, "The search never waited for the table.");
            Assert.False(request.IsCompleted, "The search answered without reading the employees.");

            await cancel.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
            await UntilAsync(async () => await WaitingAsync() == 0, "The statement was still waiting after the request was cancelled.");
            // What the api logs about the request is written by now; the table is still locked, so nothing else ended it.
            await end.WaitAsync(Patience);
        }
        finally
        {
            await transaction.RollbackAsync();
        }

        var entries = factory.Logs.Entries.ToList();
        Assert.DoesNotContain(entries, entry => entry.Level >= LogLevel.Warning);
        Assert.DoesNotContain(entries, entry => entry.AllText.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    // Asked on a connection of its own: inside a transaction pg_stat_activity is a snapshot that does not change.
    private async Task<long> WaitingAsync()
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND state = 'active' "
            + "AND wait_event_type = 'Lock' AND query LIKE '%hr.employees%' AND pid <> pg_backend_pid()", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task UntilAsync(Func<Task<bool>> condition, string failure)
    {
        var watch = Stopwatch.StartNew();
        while (!await condition())
        {
            Assert.True(watch.Elapsed < Patience, failure);
            await Task.Delay(50);
        }
    }
}
