using System.Globalization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.ResendLink;

public static class ResendLinkErrors
{
    private static readonly Error Unavailable = new(
        ErrorKind.ServiceUnavailable, "email_unavailable", "We could not send a new link. Please try again in a few minutes.");

    private static readonly Error DailyLimit = new(
        ErrorKind.ServiceUnavailable, "email_daily_limit", "We could not send a new link today. Please try again tomorrow.");

    private static readonly Error Failed = new(
        ErrorKind.ServiceUnavailable, "email_failed", "We could not send a new link. Please contact the person who invited you.");

    /// <summary>The candidate cannot repair the server and the page is public, so it says only whether waiting helps.</summary>
    internal static Error Of(EmailFailureReason reason) => reason switch
    {
        EmailFailureReason.Unavailable => Unavailable,
        EmailFailureReason.DailyLimitReached => DailyLimit,
        _ => Failed,
    };
}

/// <summary>
/// A candidate whose link expired asks for a new one. The answer reveals no more than the expired link did: no address,
/// name or status. The request has no body, so there is nothing to validate.
/// </summary>
public sealed partial class ResendLinkHandler(
    HrDbContext db, CandidateLinkService links, IEmailSender emailSender, TenantMail tenantMail, ILogger<ResendLinkHandler> logger)
{
    public async Task<Result> HandleAsync(string token, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        // An expired link is exactly the case this endpoint serves, so only the other refusals stop it here.
        if (PortalAccess.ResendDenial(candidate, now) is { } denial)
        {
            return Result.Failure(denial);
        }

        string newToken;
        try
        {
            newToken = candidate!.ResendExpiredLink(now);
        }
        catch (DomainException exception)
        {
            return Result.Failure(exception.Error);
        }

        // Database reads stay outside the try: a lock or statement timeout there is a busy system (503 database_busy), not an unsent email.
        var email = await tenantMail.RenderAsync(
            EmailTemplateKey.LinkResent,
            new Dictionary<string, string>
            {
                ["Name"] = candidate.FullName,
                ["Link"] = links.SubmissionUrl(newToken),
                ["ExpiresAt"] = candidate.TokenExpiresAt.ToString(EmailTemplateCatalog.ExpiresAtFormat, CultureInfo.InvariantCulture),
            },
            ct);
        var identity = await tenantMail.IdentityAsync(ct);
        try
        {
            // Sent under the row lock: the new link exists only if the mail went out, and a concurrent request waits
            // for the lock and then finds the old token gone. A failure leaves the old token (the button works again later).
            await emailSender.SendAsync(nameof(EmailTemplateKey.LinkResent), candidate.Email, email.Subject!, email.Body, ct, identity: identity);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // Leaving without a commit rolls back the new token. The entry never holds the address.
            LogNotSent(candidate.Id, EmailFailures.LogDetails(exception));
            return Result.Failure(ResendLinkErrors.Of(EmailFailures.ReasonOf(exception)));
        }

        db.AddCandidateAction(candidate, CandidateAuditActions.LinkResent, AuditLog.CandidateActor, now);
        await db.SaveChangesAsync(ct);
        // Not cancellable: the email is out, so abandoning the commit would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A new link for candidate {CandidateId} was not emailed ({Failure}).")]
    private partial void LogNotSent(Guid candidateId, string failure);
}
