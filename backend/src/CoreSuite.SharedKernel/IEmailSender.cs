namespace CoreSuite.SharedKernel;

/// <summary>The only way the application sends email. Sending is synchronous and plain text.</summary>
public interface IEmailSender
{
    /// <summary>Throws when email is not configured or the message could not be handed to the mail server.</summary>
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}
