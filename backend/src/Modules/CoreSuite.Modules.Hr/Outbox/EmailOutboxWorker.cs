using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>
/// Sends queued emails in the background: every <see cref="Interval"/> it asks <see cref="EmailOutboxTurns"/>
/// for the due jobs of every tenant; a tick drains the whole due backlog in turns of at most 100 jobs per tenant and honours cancellation. A
/// failing tick is logged by exception type and the loop carries on. Inert when
/// <c>EmailOutbox:WorkerEnabled</c> is <c>false</c> (the integration tests call <see cref="EmailOutboxTurns"/> themselves).
/// </summary>
public sealed partial class EmailOutboxWorker(EmailOutboxTurns turns, IConfiguration configuration, ILogger<EmailOutboxWorker> logger)
    : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("EmailOutbox:WorkerEnabled", true))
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
            await turns.RunAsync(DateTimeOffset.UtcNow, ct);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            LogTickFailed(exception.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The email outbox tick failed ({Failure}).")]
    private partial void LogTickFailed(string failure);
}
