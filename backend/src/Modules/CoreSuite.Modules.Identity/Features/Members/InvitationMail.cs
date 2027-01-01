using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Identity.Features.Members;

/// <summary>
/// Sends the invitation link, for a first invitation and for a resend alike. Synchronous and inside the caller's transaction: the
/// caller waits for the outcome, and a failed send makes it roll back (AC-33.2, AC-33.5).
/// </summary>
public sealed partial class InvitationMail(
    IdentityDbContext db, IEmailSender email, IHttpContextAccessor http, IConfiguration configuration, ILogger<InvitationMail> logger)
{
    /// <summary>Null when the email went out, otherwise why it did not. The link is a secret and goes by email only, never into a response or a log.</summary>
    public async Task<EmailFailureReason?> SendAsync(TenantInvitation invitation, string roleName, string token, CancellationToken ct)
    {
        var company = await db.Tenants.AsNoTracking().Where(tenant => tenant.Id == invitation.TenantId).Select(tenant => tenant.Name).SingleAsync(ct);
        var origin = PublicUrl.Or(configuration, http.HttpContext!.Request);
        var mail = AccountEmailTexts.MemberInvitation(invitation.Email, company, roleName, InvitationLinks.For(origin, token));
        try
        {
            await email.SendAsync(mail.Kind, mail.To, mail.Subject, mail.Body, ct);
            return null;
        }
        // Email switched off, or the mail server refusing. A timeout is a TaskCanceledException too, so only a stop asked for by the request is let through.
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // Without the address: a provider's error can repeat it. The link is never part of an exception.
            LogNotSent(EmailFailures.LogDetails(exception));
            return EmailFailures.ReasonOf(exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An invitation email was not sent ({Reason}); the request was rolled back.")]
    private partial void LogNotSent(string reason);
}
