using System.Net.Sockets;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace CoreSuite.Api.Observability;

/// <summary>
/// Does the database answer? The route is public, so the result is kept for <see cref="KeepFor"/> and only one caller at a time
/// asks the database: calling it often costs the database nothing (AC-61.7).
/// </summary>
public sealed partial class DatabaseHealthCheck(Func<CancellationToken, Task> connect, TimeProvider time, ILogger<DatabaseHealthCheck> logger)
    : IHealthCheck, IDisposable
{
    public static readonly TimeSpan KeepFor = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    private sealed record Reading(bool Answers, long AskedAt);

    private readonly SemaphoreSlim _oneAtATime = new(1, 1);

    private volatile Reading? _last;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var reading = Fresh();
        if (reading is null)
        {
            await _oneAtATime.WaitAsync(cancellationToken);
            try
            {
                // Whoever waited here takes the result of the caller before.
                reading = Fresh() ?? await AskAsync();
            }
            finally
            {
                _oneAtATime.Release();
            }
        }

        return reading.Answers ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
    }

    public void Dispose() => _oneAtATime.Dispose();

    private Reading? Fresh() => _last is { } last && time.GetElapsedTime(last.AskedAt) < KeepFor ? last : null;

    // Not cancelled with the caller's request: the result is for every caller.
    private async Task<Reading> AskAsync()
    {
        // Dated before the question, so that an outage that ends while it waits is not reported for longer than KeepFor (AC-61.5).
        var askedAt = time.GetTimestamp();
        var failure = await FailureAsync();
        var answered = _last?.Answers ?? true;
        if (failure is not null && answered)
        {
            LogDown(failure);
        }
        else if (failure is null && !answered)
        {
            LogUp();
        }

        var reading = new Reading(failure is null, askedAt);
        _last = reading;
        return reading;
    }

    /// <summary>The kind of failure (SQLSTATE, network error or exception type), or null. Never the exception's text: it names the address and the user.</summary>
    private async Task<string?> FailureAsync()
    {
        using var limit = new CancellationTokenSource(Timeout, time);
        try
        {
            // WaitAsync holds the limit also when the driver is slow to notice the cancellation; that attempt may then still be closing
            // when the next one starts, at most one every KeepFor.
            await connect(limit.Token).WaitAsync(limit.Token);
            return null;
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            return "timeout";
        }
        catch (Exception exception)
        {
            return exception switch
            {
                PostgresException refused => refused.SqlState,
                SocketException network => network.SocketErrorCode.ToString(),
                { InnerException: SocketException network } => network.SocketErrorCode.ToString(),
                _ => exception.GetType().Name,
            };
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The database does not answer ({Failure}): the health check answers 503.")]
    private partial void LogDown(string failure);

    [LoggerMessage(Level = LogLevel.Information, Message = "The database answers again: the health check answers 200.")]
    private partial void LogUp();
}
