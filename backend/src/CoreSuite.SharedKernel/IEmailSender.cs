namespace CoreSuite.SharedKernel;

/// <summary>A file sent along with an email.</summary>
/// <param name="FileName">The name the recipient sees.</param>
/// <param name="Content">The file bytes.</param>
/// <param name="ContentType">The media type; PDF unless stated otherwise.</param>
public sealed record EmailAttachment(string FileName, ReadOnlyMemory<byte> Content, string ContentType = EmailAttachment.Pdf)
{
    public const string Pdf = "application/pdf";
}

/// <summary>The only way the application sends email. Sending is synchronous; the body is plain text.</summary>
public interface IEmailSender
{
    /// <summary>
    /// Throws when email is not configured or the message could not be handed to the mail server.
    /// <paramref name="attachment"/> is optional; without it the message is plain text only.
    /// </summary>
    Task SendAsync(string to, string subject, string body, CancellationToken ct, EmailAttachment? attachment = null);
}
