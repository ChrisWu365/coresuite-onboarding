using System.Globalization;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>Turns a freshly issued token into the candidate's link and, when asked, emails it to the candidate.</summary>
public sealed partial class CandidateLinkService(
    HrDbContext db, IConfiguration configuration, IEmailSender emailSender, TenantMail tenantMail, ICurrentMember member, ILogger<CandidateLinkService> logger)
{
    // Production always sets App:PublicUrl (checked at startup); the fallback is the Vite dev server.
    internal const string DevelopmentPublicUrl = "http://localhost:5173";

    /// <summary>
    /// The candidate's personal link opens everything the candidate entered (identity, tax, bank, health), so only a caller who may
    /// read all three groups gets it back (AC-31.23). Anyone else gets no link, and the email is sent whatever <paramref name="sendEmail"/>
    /// says, or nobody would have the link.
    /// </summary>
    public async Task<CandidateLinkResponse> BuildAsync(Candidate candidate, string token, bool sendEmail, CancellationToken ct)
    {
        var submissionUrl = SubmissionUrl(token);
        var mayHoldLink = DetailAccess.Of(member).Full;
        var email = !sendEmail && mayHoldLink
            ? new LinkEmail(LinkEmailResult.NotRequested, null)
            : await TrySendAsync(candidate, submissionUrl, EmailTemplateKey.Invitation, ct);

        return new CandidateLinkResponse(
            CandidateStages.Summarise([candidate], DateTimeOffset.UtcNow)[0], mayHoldLink ? submissionUrl : null, candidate.TokenExpiresAt, email.Result,
            await db.LoadLockedTemplateAsync(candidate.ContractTemplateVersionId, ct), email.Problem);
    }

    /// <summary>
    /// Emails a replaced link in the wording of <paramref name="key"/> and describes it for the caller, who gets the link itself only
    /// with access to everything it opens (AC-31.23). The email is always sent: the old link is already dead.
    /// </summary>
    public async Task<IssuedCandidateLink> SendNewLinkAsync(
        Candidate candidate, string token, EmailTemplateKey key, CancellationToken ct, string? reason = null)
    {
        var submissionUrl = SubmissionUrl(token);
        var email = await TrySendAsync(candidate, submissionUrl, key, ct, reason);
        return new IssuedCandidateLink(DetailAccess.Of(member).Full ? submissionUrl : null, candidate.TokenExpiresAt, email.Result, email.Problem);
    }

    /// <summary>The link the candidate opens for <paramref name="token"/>; the one place it is built.</summary>
    public string SubmissionUrl(string token)
    {
        return $"{PublicUrl.Or(configuration, DevelopmentPublicUrl)}/onboard/{token}";
    }

    /// <summary>
    /// Emails the link in the wording of <paramref name="key"/>. A failed one does not throw: email is a convenience, the
    /// candidate is already saved, and a caller with full access can copy the link from the response (any other caller gets none).
    /// </summary>
    public async Task<LinkEmail> TrySendAsync(
        Candidate candidate, string submissionUrl, EmailTemplateKey key, CancellationToken ct, string? reason = null)
    {
        var expires = candidate.TokenExpiresAt.ToString(EmailTemplateCatalog.ExpiresAtFormat, CultureInfo.InvariantCulture);

        try
        {
            var email = await tenantMail.RenderAsync(
                key,
                new Dictionary<string, string>
                {
                    ["Name"] = candidate.FullName,
                    ["Position"] = candidate.PositionTitle,
                    ["Link"] = submissionUrl,
                    ["ExpiresAt"] = expires,
                    // Only the request for changes has it. The renderer inserts a value once and never scans it for placeholders.
                    ["Reason"] = reason ?? string.Empty,
                },
                ct);
            await emailSender.SendAsync(key.ToString(), candidate.Email, email.Subject!, email.Body, ct, identity: await tenantMail.IdentityAsync(ct));
            return new LinkEmail(LinkEmailResult.Sent, null);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // A mail failure (or email not being configured) must not fail the request. The entry never
            // holds the address: an email that is encrypted at rest must not be in a log.
            LogNotEmailed(candidate.Id, EmailFailures.LogDetails(exception));
            return new LinkEmail(LinkEmailResult.Failed, EmailFailures.Describe(EmailFailures.ReasonOf(exception)));
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The submission link for candidate {CandidateId} was not emailed ({Failure}).")]
    private partial void LogNotEmailed(Guid candidateId, string failure);
}
