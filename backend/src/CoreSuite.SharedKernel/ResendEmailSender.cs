using System.Net.Mail;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Resend;

namespace CoreSuite.SharedKernel;

/// <summary>Resend account used for outgoing mail. An empty <see cref="ApiKey"/> means email is switched off.</summary>
public sealed record ResendSettings(string ApiKey, string From)
{
    /// <summary>
    /// The key of the browser test stack (docker-compose.e2e.yml). It alone sends to <see cref="TestMailboxUrl"/>; every other key goes to
    /// Resend. There is no setting for the address on purpose: a wrong one on a server could hand sign-in links to someone else (AC-64.6).
    /// </summary>
    public const string TestMailboxKey = "coresuite-e2e-mailbox";

    /// <summary>The service `mailbox` of the browser test stack. The name exists only inside that stack's own Compose network.</summary>
    public const string TestMailboxUrl = "http://mailbox:8025/";

    public bool UsesTestMailbox => ApiKey == TestMailboxKey;

    /// <summary>For the start-up entry: whether email goes out, never the key.</summary>
    public string State
    {
        get
        {
            if (UsesTestMailbox)
            {
                return "test mailbox";
            }

            return ApiKey.Length > 0 ? "on" : "off";
        }
    }

    // The generated record ToString would print the API key if the settings were ever logged.
    public override string ToString() => $"ResendSettings {{ From = {From}, ApiKeySet = {ApiKey.Length > 0} }}";

    public static ResendSettings FromConfiguration(IConfiguration configuration) => new(
        configuration["Resend:ApiKey"]?.Trim() ?? string.Empty,
        configuration["Resend:From"]?.Trim() ?? string.Empty);

    /// <summary>
    /// Fails fast when email is on but the sender address is unusable, so a typo stops startup instead of
    /// failing every send. The message names the setting and never contains the key.
    /// </summary>
    public void Validate()
    {
        if (ApiKey.Length > 0 && !(MailAddress.TryCreate(From, out var address) && address.Address == From))
        {
            throw new InvalidOperationException("Resend:From must be set to a valid email address when Resend:ApiKey is set.");
        }
    }
}

public static class ResendEmailRegistration
{
    // The request waits for the send, so a dead API must not hold it for HttpClient's default 100 seconds.
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Registers <see cref="IEmailSender"/> on the Resend SDK's HttpClient; returns the builder so tests can swap the handler.</summary>
    public static IHttpClientBuilder AddResendEmail(this IServiceCollection services, ResendSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        services.AddSingleton(settings);
        // The counter wraps the real sender here, so every send of the application is counted whichever caller makes it.
        services.TryAddSingleton<EmailQuota>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ResendEmailSender>();
        services.AddSingleton<IEmailSender>(provider => new MeteredEmailSender(provider.GetRequiredService<ResendEmailSender>()));
        var builder = services.AddResend(options =>
        {
            options.ApiToken = settings.ApiKey;
            if (settings.UsesTestMailbox)
            {
                options.ApiUrl = ResendSettings.TestMailboxUrl;
            }

            // Without this the SDK returns a failed response object instead of throwing, and a failed send would pass as sent.
            options.ThrowExceptions = true;
        });
        builder.ConfigureHttpClient(client => client.Timeout = Timeout);
        builder.AddHttpMessageHandler(provider => new EmailQuotaHeaderHandler(
            provider.GetRequiredService<EmailQuota>(), provider.GetRequiredService<TimeProvider>()));
        // The singleton sender keeps one HttpClient for the process lifetime, so the factory never rotates handlers; a
        // pooled-connection lifetime makes the pool re-resolve DNS and drop dead connections instead.
        return builder.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) });
    }
}

/// <summary>Sends plain-text mail through the Resend HTTPS API. No retries here: the outbox retries with back-off.</summary>
public sealed partial class ResendEmailSender(
    IResend resend, ResendSettings settings, EmailQuota quota, TimeProvider clock, ILogger<ResendEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string kind, string to, string subject, string body, CancellationToken ct, IReadOnlyList<EmailAttachment>? attachments = null, EmailSenderIdentity? identity = null)
    {
        EnsureConfigured();
        var message = Compose(to, subject, body, identity);
        if (attachments is { Count: > 0 })
        {
            message.Attachments = [.. attachments.Select(attachment => new Resend.EmailAttachment
            {
                Filename = attachment.FileName,
                Content = attachment.Content.ToArray(),
                ContentType = attachment.ContentType,
            })];
        }

        var (requestedAt, reports, numbered) = BeforeRequest();
        await WithinQuotaAsync(() => resend.EmailSendAsync(message, ct), requestedAt);
        quota.Sent(1, requestedAt, numbered.Value ? reports : null);
    }

    public async Task<IReadOnlyList<BatchEmailResult>> SendBatchAsync(IReadOnlyList<BatchEmail> messages, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(messages);
        EnsureConfigured();
        if (messages.Count is 0 or > IEmailSender.MaxBatchSize)
        {
            throw new ArgumentException($"A batch holds 1 to {IEmailSender.MaxBatchSize} emails.", nameof(messages));
        }

        var emails = messages.Select(item => Compose(item.To, item.Subject, item.Body, item.Identity)).ToList();

        // Permissive: Resend sends the valid emails and lists the rejected ones in "errors" by index (the "data" ids
        // cover only the accepted ones). Strict would drop the whole batch for one bad address.
        var (requestedAt, reports, numbered) = BeforeRequest();
        var response = await WithinQuotaAsync(() => resend.EmailBatchAsync(emails, EmailBatchValidationMode.Permissive, ct), requestedAt);

        // Only the reason is handed on: the provider's message can echo the recipient address.
        var rejected = new Dictionary<int, EmailFailureReason>();
        foreach (var error in response.Content.Errors ?? [])
        {
            rejected[error.Index] = ResendFailures.ReasonOfRejection(error.Message);
            // The emails are out: an index outside the batch must not throw here, or the whole batch would be sent again.
            LogRejected(messages.ElementAtOrDefault(error.Index)?.Kind ?? "unknown", rejected[error.Index], ResendFailures.WithoutAddresses(error.Message ?? string.Empty));
        }

        var results = emails.Select((_, index) => rejected.TryGetValue(index, out var reason) ? new BatchEmailResult(reason) : BatchEmailResult.Ok).ToList();
        quota.Sent(results.Count(result => result.Accepted), requestedAt, numbered.Value ? reports : null);
        return results;
    }

    // What the quota needs to know from before a request: when it was made, the reports so far, and a mark for its own answer.
    private (DateTimeOffset RequestedAt, int Reports, StrongBox<bool> Numbered) BeforeRequest()
    {
        var numbered = new StrongBox<bool>();
        EmailQuotaHeaderHandler.Numbered.Value = numbered;
        return (clock.GetUtcNow(), quota.Reports, numbered);
    }

    // A used-up daily or monthly limit is its own error: the outbox leaves such jobs waiting instead of counting an attempt.
    private async Task<T> WithinQuotaAsync<T>(Func<Task<T>> send, DateTimeOffset requestedAt)
    {
        try
        {
            return await send();
        }
        catch (ResendException exception) when (exception.ErrorType is ErrorType.DailyQuotaExceeded or ErrorType.MonthlyQuotaExceeded)
        {
            quota.Refused(exception.ErrorType == ErrorType.DailyQuotaExceeded, requestedAt);
            throw new EmailQuotaExceededException("The email provider's sending limit is used up.", exception)
            {
                Daily = exception.ErrorType == ErrorType.DailyQuotaExceeded,
            };
        }
    }

    // The company speaks (AC-34.19): its name is the display name next to the platform's own address, so the sending domain stays verified.
    // MailAddress quotes a name with a comma or a quote and refuses a line break; breaks are removed first, so a name cannot add a header or a
    // second sender. Replies go to the company's own address when it has one (AC-34.20).
    private EmailMessage Compose(string to, string subject, string body, EmailSenderIdentity? identity)
    {
        var message = new EmailMessage { From = FromOf(identity), Subject = subject, TextBody = body };
        message.To.Add(to);
        if (identity?.ReplyTo is { Length: > 0 } replyTo)
        {
            message.ReplyTo = replyTo;
        }

        return message;
    }

    private string FromOf(EmailSenderIdentity? identity)
    {
        var name = identity?.DisplayName.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal).Trim();
        return string.IsNullOrEmpty(name) ? settings.From : new MailAddress(settings.From, name).ToString();
    }

    private void EnsureConfigured()
    {
        if (settings.ApiKey.Length == 0)
        {
            // Thrown before any HTTP call; callers report the message as not sent.
            throw new EmailNotConfiguredException();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The email service rejected one email of a batch of kind {Kind} ({Reason}): {Details}")]
    private partial void LogRejected(string kind, EmailFailureReason reason, string details);
}
