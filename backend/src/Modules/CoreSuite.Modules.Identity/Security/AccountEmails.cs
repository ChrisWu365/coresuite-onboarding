using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>The kinds of account email; each is the label of the email delivery counter.</summary>
public static class AccountEmailKinds
{
    public const string PasswordReset = "PasswordReset";

    public const string PasswordChanged = "PasswordChanged";

    public const string TwoFactorMoved = "TwoFactorMoved";

    public const string MemberInvitation = "MemberInvitation";

    public const string OwnerReplacementInvited = "OwnerReplacementInvited";

    public const string TwoFactorReset = "TwoFactorReset";

    public const string DataExportStarted = "DataExportStarted";

    public const string CompanyDeletionScheduled = "CompanyDeletionScheduled";

    public const string CompanyDeletionCancelled = "CompanyDeletionCancelled";

    public const string CompanyDeletionReminder = "CompanyDeletionReminder";

    public const string CompanyDeleted = "CompanyDeleted";

    public const string CompanyDeletionProof = "CompanyDeletionProof";
}

/// <summary>One plain-text account email waiting to be sent.</summary>
public sealed record AccountEmail(string Kind, string To, string Subject, string Body);

/// <summary>
/// A bounded in-memory queue between a request and the one background sender, so a page never waits for the mail server and
/// its time does not show whether an email was sent (AC-32.2). An email still queued when the process stops is lost, which the
/// human accepted at Gate 1b: the person asks again. When the queue is full the email is dropped and logged.
/// </summary>
public sealed partial class AccountEmailChannel(ILogger<AccountEmailChannel> logger)
{
    public const int Capacity = 500;

    private readonly Channel<AccountEmail> _channel = Channel.CreateBounded<AccountEmail>(
        new BoundedChannelOptions(Capacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

    public ChannelReader<AccountEmail> Reader => _channel.Reader;

    public void Enqueue(AccountEmail email)
    {
        if (!_channel.Writer.TryWrite(email))
        {
            LogFull(email.Kind);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The account email queue is full: an email of kind {Kind} was dropped.")]
    private partial void LogFull(string kind);
}
