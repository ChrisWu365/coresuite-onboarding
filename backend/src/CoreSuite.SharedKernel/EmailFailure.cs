using System.Net.Sockets;

namespace CoreSuite.SharedKernel;

/// <summary>Why an email was not sent. Names are stored with the email jobs, so a name is never changed or reused.</summary>
public enum EmailFailureReason
{
    /// <summary>A reason this version does not know; the log entry of the send has the details.</summary>
    Unknown,

    /// <summary>The server has no key for the email service.</summary>
    NotConfigured,

    /// <summary>The service does not accept the recipient's address.</summary>
    InvalidRecipient,

    /// <summary>The service does not let this server send from its address, for example because the domain is not verified.</summary>
    SenderNotVerified,

    /// <summary>The service refuses the key of this server.</summary>
    KeyRefused,

    DailyLimitReached,

    MonthlyLimitReached,

    /// <summary>A timeout, a network failure or a fault of the service: the only reason that goes away by itself within minutes.</summary>
    Unavailable,
}

/// <summary>Email is switched off: the server has no key for the email service.</summary>
public sealed class EmailNotConfiguredException : Exception
{
    public EmailNotConfiguredException()
        : base("Email is not configured: Resend:ApiKey is empty.")
    {
    }

    public EmailNotConfiguredException(string message)
        : base(message)
    {
    }

    public EmailNotConfiguredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// The one place that turns a failed send into what a person reads: what is wrong and what to do about it. "Try again" is said only
/// when trying again can help.
/// </summary>
public static class EmailFailures
{
    /// <summary>The reason behind an exception of <see cref="IEmailSender"/>.</summary>
    public static EmailFailureReason ReasonOf(Exception exception) => exception switch
    {
        EmailNotConfiguredException => EmailFailureReason.NotConfigured,
        EmailQuotaExceededException { Daily: true } => EmailFailureReason.DailyLimitReached,
        EmailQuotaExceededException => EmailFailureReason.MonthlyLimitReached,
        // HttpClient reports its own timeout as a cancelled task.
        HttpRequestException or SocketException or TimeoutException or OperationCanceledException => EmailFailureReason.Unavailable,
        _ => ResendFailures.ReasonOf(exception),
    };

    /// <summary>
    /// Everything known about a failed send, for the log only: every exception of the chain with its stack, and the service's answer
    /// without email addresses. Any other exception than those of the mail path is named without its message.
    /// </summary>
    public static string LogDetails(Exception exception) => ResendFailures.Details(exception);

    /// <summary>The cause and the way out, for the members of a company. They cannot change the server, so they are told whom to ask.</summary>
    public static string Describe(EmailFailureReason reason) => reason switch
    {
        EmailFailureReason.NotConfigured => "Email is not set up on this server. Ask your system administrator to set it up.",
        EmailFailureReason.InvalidRecipient => "The recipient's email address is not valid. Check it for typing mistakes.",
        EmailFailureReason.SenderNotVerified =>
            "The email service does not accept this server's sender address. Ask your system administrator to verify the sending domain.",
        EmailFailureReason.KeyRefused => "The email service refused this server's access key. Ask your system administrator to check the email settings.",
        EmailFailureReason.DailyLimitReached => "Today's email limit is used up. Try again tomorrow.",
        EmailFailureReason.MonthlyLimitReached => "This month's email limit is used up. Ask your system administrator to raise it.",
        EmailFailureReason.Unavailable => "The email service did not answer. Try again in a few minutes.",
        _ => "Something unexpected went wrong. Ask your system administrator to check the server log.",
    };

    /// <summary>The same for the platform console, whose users run the server: it names the setting to change.</summary>
    public static string DescribeForOperator(EmailFailureReason reason) => reason switch
    {
        EmailFailureReason.NotConfigured => "Email is not set up. Set RESEND_API_KEY and EMAIL_FROM on the server and restart it.",
        EmailFailureReason.SenderNotVerified => "Resend does not accept the sender address. Verify the domain of EMAIL_FROM in Resend.",
        EmailFailureReason.KeyRefused => "Resend refused the access key. Check RESEND_API_KEY on the server.",
        EmailFailureReason.MonthlyLimitReached => "This month's email limit is used up. Raise it in Resend.",
        EmailFailureReason.Unknown => "Something unexpected went wrong. Check the server log.",
        _ => Describe(reason),
    };

    /// <summary>The machine-readable code of the answer.</summary>
    public static string CodeOf(EmailFailureReason reason) => reason switch
    {
        EmailFailureReason.NotConfigured => "email_not_configured",
        EmailFailureReason.InvalidRecipient => "email_recipient_invalid",
        EmailFailureReason.SenderNotVerified => "email_sender_not_verified",
        EmailFailureReason.KeyRefused => "email_key_refused",
        EmailFailureReason.DailyLimitReached => "email_daily_limit",
        EmailFailureReason.MonthlyLimitReached => "email_monthly_limit",
        EmailFailureReason.Unavailable => "email_unavailable",
        _ => "email_failed",
    };

    /// <summary>A 502 for a request that waited for the email: <paramref name="outcome"/> says what did not happen, the reason follows.</summary>
    public static Error ToError(EmailFailureReason reason, string outcome) =>
        new(ErrorKind.BadGateway, CodeOf(reason), $"{outcome} {Describe(reason)}");
}
