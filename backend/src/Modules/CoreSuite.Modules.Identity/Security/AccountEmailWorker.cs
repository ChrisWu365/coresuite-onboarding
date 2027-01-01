using CoreSuite.SharedKernel;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// Sends the queued account emails one by one through the application's email port. A failure (email switched off, the mail
/// server refusing) is logged with the kind and the exception type only, never the address: provider errors can echo it.
/// </summary>
public sealed partial class AccountEmailWorker(AccountEmailChannel queue, IEmailSender sender, ILogger<AccountEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var email in queue.Reader.ReadAllAsync(stoppingToken))
            {
                await SendAsync(email, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutdown: what is still queued is lost, as agreed.
        }
    }

    private async Task SendAsync(AccountEmail email, CancellationToken ct)
    {
        try
        {
            await sender.SendAsync(email.Kind, email.To, email.Subject, email.Body, ct);
        }
        // A timeout of the mail server is a TaskCanceledException too, so only a stop requested by the host is let through.
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            LogNotSent(email.Kind, EmailFailures.LogDetails(exception));
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An account email of kind {Kind} was not sent ({Reason}).")]
    private partial void LogNotSent(string kind, string reason);
}
