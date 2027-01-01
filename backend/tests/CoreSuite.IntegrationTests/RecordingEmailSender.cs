using System.Collections.Concurrent;
using CoreSuite.SharedKernel;

namespace CoreSuite.IntegrationTests;

// Kind is what the sender was told the email is (the delivery counter's label).
public sealed record SentEmail(string To, string Subject, string Body, IReadOnlyList<EmailAttachment>? Attachments = null, string Kind = "", EmailSenderIdentity? Identity = null)
{
    /// <summary>The only attachment of a one-attachment email (every email before the completion email has at most one).</summary>
    public EmailAttachment? Attachment => Attachments?.SingleOrDefault();
}

public sealed class RecordingEmailSender : IEmailSender
{
    /// <summary>A recipient containing this marker makes the send fail, as an unreachable mail server would.</summary>
    public const string FailingRecipientMarker = "undeliverable";

    private readonly ConcurrentQueue<SentEmail> _sent = new();

    public IReadOnlyCollection<SentEmail> Sent => _sent;

    /// <summary>Counts every call, including the ones that fail.</summary>
    public int Attempts => _attempts;

    private int _attempts;

    /// <summary>Runs after the call is counted and before it succeeds; a test makes it wait on a gate or throw. Reset it when done.
    /// Shared by every test of the collection, so it is safe only because the tests of one collection run serially.</summary>
    public Func<Task>? BeforeSend { get; set; }

    public async Task SendAsync(string kind, string to, string subject, string body, CancellationToken ct, IReadOnlyList<EmailAttachment>? attachments = null, EmailSenderIdentity? identity = null)
    {
        Interlocked.Increment(ref _attempts);
        if (BeforeSend is { } hook)
        {
            await hook();
        }

        if (to.Contains(FailingRecipientMarker, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The mail server refused the message.");
        }

        _sent.Enqueue(new SentEmail(to, subject, body, attachments, kind, identity));
    }

    /// <summary>Number of batch requests, including the ones that fail.</summary>
    public int BatchRequests => _batchRequests;

    private int _batchRequests;

    /// <summary>Runs before a batch succeeds (after it is counted); a test makes it throw to fail the whole request. Reset it when done.</summary>
    public Func<Task>? BeforeSendBatch { get; set; }

    /// <summary>Replaces the results of a batch (a test returns the wrong number of them). Reset it when done.</summary>
    public Func<IReadOnlyList<BatchEmailResult>, IReadOnlyList<BatchEmailResult>>? ShapeBatchResults { get; set; }

    /// <summary>Like <see cref="SendAsync"/> per message, but a failing recipient fails only its own result.</summary>
    public async Task<IReadOnlyList<BatchEmailResult>> SendBatchAsync(IReadOnlyList<BatchEmail> messages, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(messages.Count, IEmailSender.MaxBatchSize);
        Interlocked.Increment(ref _batchRequests);
        Interlocked.Add(ref _attempts, messages.Count);
        if (BeforeSendBatch is { } hook)
        {
            await hook();
        }

        var results = new List<BatchEmailResult>();
        foreach (var message in messages)
        {
            if (message.To.Contains(FailingRecipientMarker, StringComparison.Ordinal))
            {
                results.Add(new BatchEmailResult(EmailFailureReason.InvalidRecipient));
                continue;
            }

            _sent.Enqueue(new SentEmail(message.To, message.Subject, message.Body, null, message.Kind, message.Identity));
            results.Add(BatchEmailResult.Ok);
        }

        return ShapeBatchResults is { } shape ? shape(results) : results;
    }
}
