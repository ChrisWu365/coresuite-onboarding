using System.Diagnostics.Metrics;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Counts every email send attempt, direct or from a batch, by kind and outcome (AC-18.2). The labels are the email kind
/// and <c>sent</c> / <c>failed</c> / <c>deferred</c> only: an address, a name or an id in a label would leak personal data and multiply series.
/// </summary>
public sealed class MeteredEmailSender(IEmailSender inner) : IEmailSender
{
    public const string MeterName = "CoreSuite.Email";

    public const string CounterName = "coresuite.email.messages";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> Messages = Meter.CreateCounter<long>(CounterName, unit: "{message}", description: "Email send attempts by kind and outcome.");

    public async Task SendAsync(string kind, string to, string subject, string body, CancellationToken ct, IReadOnlyList<EmailAttachment>? attachments = null, EmailSenderIdentity? identity = null)
    {
        try
        {
            await inner.SendAsync(kind, to, subject, body, ct, attachments, identity);
        }
        catch (EmailQuotaExceededException)
        {
            // Not a failed delivery: the email waits for the next day, and the alert on failures stays quiet.
            Count(kind, "deferred", 1);
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A cancelled send (shutdown, a client that left) is not a delivery failure: it is rethrown uncounted.
            Count(kind, "failed", 1);
            throw;
        }

        Count(kind, "sent", 1);
    }

    public async Task<IReadOnlyList<BatchEmailResult>> SendBatchAsync(IReadOnlyList<BatchEmail> messages, CancellationToken ct)
    {
        IReadOnlyList<BatchEmailResult> results;
        try
        {
            results = await inner.SendBatchAsync(messages, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The whole request failed: nothing is known to be sent, so every message counts as failed, or as deferred
            // when the sending limit is used up.
            foreach (var group in messages.GroupBy(message => message.Kind))
            {
                Count(group.Key, exception is EmailQuotaExceededException ? "deferred" : "failed", group.Count());
            }

            throw;
        }

        for (var index = 0; index < messages.Count; index++)
        {
            // A missing result (a sender that answers short) is not a delivery either.
            Count(messages[index].Kind, index < results.Count && results[index].Accepted ? "sent" : "failed", 1);
        }

        return results;
    }

    private static void Count(string kind, string outcome, long count)
    {
        Messages.Add(count, new KeyValuePair<string, object?>("email.kind", kind), new KeyValuePair<string, object?>("outcome", outcome));
        // OpenTelemetry creates a series on its first Add, so a kind whose first send fails would start at 1 and Prometheus
        // increase() would read 0. Adding 0 to the other outcome makes both series of a kind exist from its first send.
        Messages.Add(0, new KeyValuePair<string, object?>("email.kind", kind), new KeyValuePair<string, object?>("outcome", outcome == "sent" ? "failed" : "sent"));
    }
}
