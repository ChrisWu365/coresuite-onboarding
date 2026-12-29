using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Row locks (or one advisory lock) held in an open transaction on a second connection until disposed or released.</summary>
internal sealed class HeldLocks : IAsyncDisposable
{
    private readonly NpgsqlConnection _connection;
    private NpgsqlTransaction? _transaction;

    private HeldLocks(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        _connection = connection;
        _transaction = transaction;
    }

    /// <summary><c>FOR UPDATE</c> on every row of each table that matches <paramref name="condition"/> (SQL written by the test, never input).</summary>
    public static async Task<HeldLocks> TakeAsync(string connectionString, string condition, IEnumerable<string> tables)
    {
        var held = await OpenAsync(connectionString);
        foreach (var table in tables)
        {
            await held.ExecuteAsync($"SELECT 1 FROM hr.{table} WHERE {condition} FOR UPDATE");
        }

        return held;
    }

    /// <summary>Runs one statement of the test (a <c>SELECT … FOR …</c> on an <c>identity</c> row) and keeps its transaction open.</summary>
    public static async Task<HeldLocks> TakeSqlAsync(string connectionString, string sql)
    {
        var held = await OpenAsync(connectionString);
        await held.ExecuteAsync(sql);
        return held;
    }

    public static async Task<HeldLocks> TakeAdvisoryAsync(string connectionString, string key)
    {
        var held = await OpenAsync(connectionString);
        await using var command = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtextextended(@key, 0))", held._connection, held._transaction);
        command.Parameters.AddWithValue("key", key);
        await command.ExecuteNonQueryAsync();
        return held;
    }

    /// <summary>
    /// Returns once <paramref name="count"/> other transactions queue for the advisory lock of <paramref name="key"/>; PostgreSQL
    /// grants it to them in the order they arrived. Fails when <paramref name="request"/> ends before that many queue.
    /// </summary>
    public async Task WaitForAdvisoryWaitersAsync(string key, int count, Task request)
    {
        const string sql = """
            SELECT count(*) FROM pg_locks, hashtextextended(@key, 0) AS h
            WHERE locktype = 'advisory' AND NOT granted AND ((classid::bigint << 32) | objid::bigint) = h
              AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
            """;
        await using var command = new NpgsqlCommand(sql, _connection, _transaction);
        command.Parameters.AddWithValue("key", key);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while ((long)(await command.ExecuteScalarAsync(limit.Token))! < count)
        {
            Assert.False(request.IsCompleted, "The request ended without waiting for the lock of the email.");
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }
    }

    /// <summary>One more statement of the test inside the held transaction.</summary>
    public Task RunAsync(string sql) => ExecuteAsync(sql);

    public async Task ReleaseAsync()
    {
        if (_transaction is { } transaction)
        {
            _transaction = null;
            await transaction.CommitAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ReleaseAsync();
        await _connection.DisposeAsync();
    }

    private static async Task<HeldLocks> OpenAsync(string connectionString)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        return new HeldLocks(connection, await connection.BeginTransactionAsync());
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = new NpgsqlCommand(sql, _connection, _transaction);
        await command.ExecuteNonQueryAsync();
    }
}
