namespace CoreSuite.SharedKernel;

/// <summary>A file sent along with an email.</summary>
/// <param name="FileName">The name the recipient sees.</param>
/// <param name="Content">The file bytes.</param>
/// <param name="ContentType">The media type; PDF unless stated otherwise.</param>
public sealed record EmailAttachment(string FileName, ReadOnlyMemory<byte> Content, string ContentType = EmailAttachment.Pdf)
{
    public const string Pdf = "application/pdf";
}

/// <summary>One plain-text email of a batch. There is no attachment member: batches never carry attachments. <paramref name="Kind"/> labels the delivery counter.</summary>
public sealed record BatchEmail(string Kind, string To, string Subject, string Body);

/// <summary>The outcome of one email of a batch; <see cref="Failure"/> is an exception-type-like name, never an address or a key.</summary>
public sealed record BatchEmailResult(string? Failure)
{
    public bool Accepted => Failure is null;

    public static BatchEmailResult Ok { get; } = new((string?)null);
}

/// <summary>The only way the application sends email. Sending is synchronous; the body is plain text.</summary>
public interface IEmailSender
{
    /// <summary>
    /// Throws when email is not configured or the message could not be handed to the mail server.
    /// <paramref name="kind"/> names the sort of email (an email template key); it labels the delivery counter and is never an address or an id.
    /// <paramref name="attachments"/> is optional; without it the message is plain text only.
    /// </summary>
    Task SendAsync(string kind, string to, string subject, string body, CancellationToken ct, IReadOnlyList<EmailAttachment>? attachments = null);

    /// <summary>The most emails one <see cref="SendBatchAsync"/> call takes (the Resend batch limit).</summary>
    const int MaxBatchSize = 100;

    /// <summary>
    /// Sends up to <see cref="MaxBatchSize"/> emails in one request and returns one result per message, in order: a
    /// message the provider rejects is a failed result, the others are accepted. Throws when the whole request fails
    /// (email not configured, timeout, 4xx / 5xx); then nothing is known to be sent.
    /// </summary>
    Task<IReadOnlyList<BatchEmailResult>> SendBatchAsync(IReadOnlyList<BatchEmail> messages, CancellationToken ct);
}
