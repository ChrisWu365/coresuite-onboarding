using System.Net.Sockets;
using CoreSuite.Api.Observability;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace CoreSuite.UnitTests;

/// <summary>Slice 61: the health check never burdens the database, however often it is called, and never waits for it for long.</summary>
public sealed class DatabaseHealthCheckTests : IDisposable
{
    private readonly Clock _clock = new();

    private readonly Entries _log = new();

    private readonly DatabaseHealthCheck _check;

    private Func<CancellationToken, Task> _database = _ => Task.CompletedTask;

    private int _connections;

    public DatabaseHealthCheckTests() => _check = new DatabaseHealthCheck(
        ct =>
        {
            Interlocked.Increment(ref _connections);
            return _database(ct);
        },
        _clock,
        _log);

    public void Dispose() => _check.Dispose();

    private async Task<HealthStatus> AskAsync() => (await _check.CheckHealthAsync(new HealthCheckContext())).Status;

    private static Task Down(CancellationToken ct) => Task.FromException(new InvalidOperationException("Failed to connect to 10.0.0.5"));

    [Fact]
    [Trait("AC", "AC-61.7")]
    public async Task A_result_good_or_bad_is_kept_for_ten_seconds()
    {
        foreach (var (database, status) in new (Func<CancellationToken, Task>, HealthStatus)[] { (_ => Task.CompletedTask, HealthStatus.Healthy), (Down, HealthStatus.Unhealthy) })
        {
            _connections = 0;
            _database = database;
            Assert.Equal(status, await AskAsync());
            _clock.Advance(DatabaseHealthCheck.KeepFor - TimeSpan.FromMilliseconds(1));
            Assert.Equal(status, await AskAsync());
            Assert.Equal(1, _connections);

            _clock.Advance(TimeSpan.FromMilliseconds(1));
            Assert.Equal(status, await AskAsync());
            Assert.Equal(2, _connections);
            _clock.Advance(DatabaseHealthCheck.KeepFor);
        }
    }

    [Fact]
    [Trait("AC", "AC-61.7")]
    public async Task Callers_at_the_same_time_share_one_connection_also_when_the_one_that_opened_it_or_one_that_waits_gives_up()
    {
        var answer = new TaskCompletionSource();
        _database = ct => answer.Task.WaitAsync(ct);
        using var gone = new CancellationTokenSource();
        var first = _check.CheckHealthAsync(new HealthCheckContext(), gone.Token);
        Assert.Equal(1, _connections);
        var waiting = _check.CheckHealthAsync(new HealthCheckContext(), gone.Token);
        var callers = Enumerable.Range(0, 50).Select(_ => AskAsync()).ToList();

        await gone.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        answer.SetResult();

        // The connection belongs to every caller: a browser that is closed must not report an outage to the others.
        Assert.All(await Task.WhenAll(callers), status => Assert.Equal(HealthStatus.Healthy, status));
        Assert.Equal(HealthStatus.Healthy, (await first).Status);
        Assert.Equal(1, _connections);
        Assert.Empty(_log.Written);
    }

    [Fact]
    [Trait("AC", "AC-61.9")]
    public async Task An_unreachable_server_is_named_by_its_network_error()
    {
        _database = _ => Task.FromException(new InvalidOperationException("Failed to connect to 10.0.0.5", new SocketException((int)SocketError.ConnectionRefused)));

        Assert.Equal(HealthStatus.Unhealthy, await AskAsync());

        var entry = Assert.Single(_log.Written);
        Assert.Contains("ConnectionRefused", entry.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("10.0.0.5", entry.Text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-61.5")]
    public async Task A_database_that_never_answers_is_down_after_the_time_limit_even_if_the_driver_does_not_stop()
    {
        _database = _ => new TaskCompletionSource().Task;
        var asked = AskAsync();
        Assert.False(asked.IsCompleted);

        _clock.Advance(DatabaseHealthCheck.Timeout);

        Assert.Equal(HealthStatus.Unhealthy, await asked.WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.Contains("timeout", Assert.Single(_log.Written).Text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-61.5")]
    [Trait("AC", "AC-61.9")]
    public async Task An_outage_writes_one_entry_when_it_starts_and_one_when_it_ends()
    {
        await AskAsync();
        Assert.Empty(_log.Written);

        _database = Down;
        for (var i = 0; i < 3; i++)
        {
            _clock.Advance(DatabaseHealthCheck.KeepFor);
            Assert.Equal(HealthStatus.Unhealthy, await AskAsync());
        }

        _database = _ => Task.CompletedTask;
        for (var i = 0; i < 3; i++)
        {
            _clock.Advance(DatabaseHealthCheck.KeepFor);
            Assert.Equal(HealthStatus.Healthy, await AskAsync());
        }

        Assert.Equal([LogLevel.Error, LogLevel.Information], _log.Written.Select(entry => entry.Level));
        Assert.Contains("InvalidOperationException", _log.Written[0].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("10.0.0.5", _log.Written[0].Text, StringComparison.Ordinal);
    }

    /// <summary>A clock that stands still until it is moved; timers fire when it passes their time.</summary>
    private sealed class Clock : TimeProvider
    {
        private readonly List<Timer> _timers = [];

        private long _now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _now;

        public void Advance(TimeSpan by)
        {
            _now += by.Ticks;
            foreach (var timer in _timers.Where(timer => timer.Due <= _now).ToList())
            {
                _timers.Remove(timer);
                timer.Fire();
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new Timer(this, () => callback(state), _now + dueTime.Ticks);
            _timers.Add(timer);
            return timer;
        }

        private sealed class Timer(Clock clock, Action fire, long due) : ITimer
        {
            public long Due { get; } = due;

            public void Fire() => fire();

            public bool Change(TimeSpan dueTime, TimeSpan period) => false;

            public void Dispose() => clock._timers.Remove(this);

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class Entries : ILogger<DatabaseHealthCheck>
    {
        public List<(LogLevel Level, string Text)> Written { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Written.Add((logLevel, $"{formatter(state, exception)} {exception}"));
    }
}
