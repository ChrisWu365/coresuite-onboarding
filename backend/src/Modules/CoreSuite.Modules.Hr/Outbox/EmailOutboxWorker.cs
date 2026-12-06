using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>
/// Sends queued emails in the background: every <see cref="Interval"/> it asks a fresh <see cref="EmailOutboxProcessor"/>
/// for the due jobs; a tick drains the whole due backlog in sequential batches of 100 and honours cancellation. A
/// failing tick is logged by exception type and the loop carries on. Inert when
/// <c>EmailOutbox:WorkerEnabled</c> is <c>false</c> (the integration tests call the processor themselves).
/// </summary>
public sealed partial class EmailOutboxWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<EmailOutboxWorker> logger)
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
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>().ProcessDueAsync(DateTimeOffset.UtcNow, ct);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            LogTickFailed(exception.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The email outbox tick failed ({Failure}).")]
    private partial void LogTickFailed(string failure);
}
