using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using MimeKit;

namespace CoreSuite.SharedKernel;

/// <summary>SMTP account used for outgoing mail. An empty <see cref="Host"/> means email is switched off.</summary>
public sealed record SmtpSettings(string Host, int Port, string User, string Password, string From)
{
    public const int DefaultPort = 587;

    // The generated record ToString would print the password if the settings were ever logged.
    public override string ToString() => $"SmtpSettings {{ Host = {Host}, Port = {Port} }}";

    public static SmtpSettings FromConfiguration(IConfiguration configuration) => new(
        configuration["Smtp:Host"]?.Trim() ?? string.Empty,
        int.TryParse(configuration["Smtp:Port"], out var port) ? port : DefaultPort,
        configuration["Smtp:User"]?.Trim() ?? string.Empty,
        configuration["Smtp:Password"] ?? string.Empty,
        configuration["Smtp:From"]?.Trim() ?? string.Empty);
}

/// <summary>Sends plain-text mail through an SMTP submission server, always upgrading the connection with STARTTLS.</summary>
public sealed class SmtpEmailSender(SmtpSettings settings) : IEmailSender
{
    // The request waits for the send, so a dead mail server must not hold it for the default two minutes.
    private const int TimeoutMilliseconds = 10_000;

    public async Task SendAsync(string to, string subject, string body, CancellationToken ct, EmailAttachment? attachment = null)
    {
        if (settings.Host.Length == 0)
        {
            // Thrown before any connection attempt; callers report the message as not sent.
            throw new InvalidOperationException("Email is not configured: Smtp:Host is empty.");
        }

        using var message = BuildMessage(settings, to, subject, body, attachment);

        using var client = new SmtpClient { Timeout = TimeoutMilliseconds };
        await client.ConnectAsync(settings.Host, settings.Port, SecureSocketOptions.StartTls, ct);
        if (settings.User.Length > 0)
        {
            await client.AuthenticateAsync(settings.User, settings.Password, ct);
        }

        await client.SendAsync(message, ct);
        await client.DisconnectAsync(quit: true, ct);
    }

    /// <summary>Builds the message: plain text, or a multipart message when there is an attachment.</summary>
    public static MimeMessage BuildMessage(SmtpSettings settings, string to, string subject, string body, EmailAttachment? attachment)
    {
        ArgumentNullException.ThrowIfNull(settings);
        // Many providers accept only the authenticated account as sender, so it is the default "from" address.
        var from = settings.From.Length > 0 ? settings.From : settings.User;
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        if (attachment is null)
        {
            message.Body = new TextPart("plain") { Text = body };
            return message;
        }

        var builder = new BodyBuilder { TextBody = body };
        builder.Attachments.Add(attachment.FileName, attachment.Content.ToArray(), ContentType.Parse(attachment.ContentType));
        message.Body = builder.ToMessageBody();
        return message;
    }
}
