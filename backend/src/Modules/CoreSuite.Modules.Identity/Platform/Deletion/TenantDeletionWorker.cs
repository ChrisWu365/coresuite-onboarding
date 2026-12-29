using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>
/// Runs <see cref="TenantDeletionRounds"/> at the start and every 5 minutes. Inert when <c>TenantDeletion:WorkerEnabled</c> is
/// <c>false</c> (the integration tests run the rounds themselves).
/// </summary>
public sealed partial class TenantDeletionWorker(
    TenantDeletionRounds rounds, IConfiguration configuration, ILogger<TenantDeletionWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("TenantDeletion:WorkerEnabled", true))
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                await TickAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // The application is stopping.
        }
    }

    private async Task TickAsync(CancellationToken ct)
    {
        try
        {
            await rounds.RunAsync(ct);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            LogTickFailed(exception.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The company deletion round failed ({Failure}).")]
    private partial void LogTickFailed(string failure);
}
