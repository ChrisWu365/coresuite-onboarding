namespace CoreSuite.SharedKernel;

/// <summary>A file sent along with an email.</summary>
/// <param name="FileName">The name the recipient sees.</param>
/// <param name="Content">The file bytes.</param>
/// <param name="ContentType">The media type; PDF unless stated otherwise.</param>
public sealed record EmailAttachment(string FileName, ReadOnlyMemory<byte> Content, string ContentType = EmailAttachment.Pdf)
{
    public const string Pdf = "application/pdf";
}

/// <summary>Who an email says it is from: the display name next to the platform's own sending address, and where replies go.</summary>
/// <param name="DisplayName">The company's name; the address stays the platform's.</param>
/// <param name="ReplyTo">The reply-to address; null for none.</param>
public sealed record EmailSenderIdentity(string DisplayName, string? ReplyTo);

/// <summary>One plain-text email of a batch. There is no attachment member: batches never carry attachments. <paramref name="Kind"/> labels the delivery counter; <paramref name="Identity"/> is the company the email speaks for, none for the platform itself.</summary>
public sealed record BatchEmail(string Kind, string To, string Subject, string Body, EmailSenderIdentity? Identity = null);

/// <summary>The outcome of one email of a batch; <see cref="Failure"/> is the reason, null when it was accepted.</summary>
public sealed record BatchEmailResult(EmailFailureReason? Failure)
{
    public bool Accepted => Failure is null;

    public static BatchEmailResult Ok { get; } = new((EmailFailureReason?)null);
}

/// <summary>The only way the application sends email. Sending is synchronous; the body is plain text.</summary>
public interface IEmailSender
{
    /// <summary>
    /// Throws when email is not configured or the message could not be handed to the mail server; <see cref="EmailFailures.ReasonOf"/> names the reason.
    /// <paramref name="kind"/> names the sort of email (an email template key); it labels the delivery counter and is never an address or an id.
    /// <paramref name="attachments"/> is optional; without it the message is plain text only.
    /// <paramref name="identity"/> is optional; without it the email comes from the platform's own sender with no reply-to.
    /// </summary>
    Task SendAsync(string kind, string to, string subject, string body, CancellationToken ct, IReadOnlyList<EmailAttachment>? attachments = null, EmailSenderIdentity? identity = null);

    /// <summary>The most emails one <see cref="SendBatchAsync"/> call takes (the Resend batch limit).</summary>
    const int MaxBatchSize = 100;

    /// <summary>
    /// Sends up to <see cref="MaxBatchSize"/> emails in one request and returns one result per message, in order: a
    /// message the provider rejects is a failed result, the others are accepted. Throws when the whole request fails
    /// (email not configured, timeout, 4xx / 5xx); then nothing is known to be sent.
    /// </summary>
    Task<IReadOnlyList<BatchEmailResult>> SendBatchAsync(IReadOnlyList<BatchEmail> messages, CancellationToken ct);
}
