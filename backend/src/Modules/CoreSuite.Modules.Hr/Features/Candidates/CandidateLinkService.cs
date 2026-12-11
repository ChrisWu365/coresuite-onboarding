using System.Globalization;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>Turns a freshly issued token into the candidate's link and, when asked, emails it to the candidate.</summary>
public sealed partial class CandidateLinkService(
    HrDbContext db, IConfiguration configuration, IEmailSender emailSender, ILogger<CandidateLinkService> logger)
{
    // Production always sets App:PublicUrl (checked at startup); the fallback is the Vite dev server.
    internal const string DevelopmentPublicUrl = "http://localhost:5173";

    public async Task<CandidateLinkResponse> BuildAsync(Candidate candidate, string token, bool sendEmail, CancellationToken ct)
    {
        var submissionUrl = SubmissionUrl(token);
        var emailSent = sendEmail && await TrySendAsync(candidate, submissionUrl, EmailTemplateKey.Invitation, ct);

        return new CandidateLinkResponse(
            CandidateSummary.From(candidate), submissionUrl, candidate.TokenExpiresAt, emailSent,
            await db.LoadLockedTemplateAsync(candidate.ContractTemplateVersionId, ct));
    }

    /// <summary>The link the candidate opens for <paramref name="token"/>; the one place it is built.</summary>
    public string SubmissionUrl(string token)
    {
        var publicUrl = configuration["App:PublicUrl"]?.TrimEnd('/');
        return $"{(string.IsNullOrWhiteSpace(publicUrl) ? DevelopmentPublicUrl : publicUrl)}/apply/{token}";
    }

    /// <summary>
    /// Emails the link in the wording of <paramref name="key"/>. False when it did not go out: email is a convenience, the
    /// candidate is already saved, and the admin can copy the link from the response.
    /// </summary>
    public async Task<bool> TrySendAsync(Candidate candidate, string submissionUrl, EmailTemplateKey key, CancellationToken ct)
    {
        var expires = candidate.TokenExpiresAt.ToString(EmailTemplateCatalog.ExpiresAtFormat, CultureInfo.InvariantCulture);

        try
        {
            var email = await db.RenderEmailAsync(
                key,
                new Dictionary<string, string>
                {
                    ["Name"] = candidate.FullName,
                    ["Position"] = candidate.PositionTitle,
                    ["Link"] = submissionUrl,
                    ["ExpiresAt"] = expires,
                },
                ct);
            await emailSender.SendAsync(key.ToString(), candidate.Email, email.Subject!, email.Body, ct);
            return true;
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // A mail failure (or email not being configured) must not fail the request. Only the exception type is
            // logged: Resend error responses can echo the recipient address, which would put an email that is
            // encrypted at rest into the log in plain text.
            LogNotEmailed(candidate.Id, exception.GetType().Name);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The submission link for candidate {CandidateId} was not emailed ({Failure}).")]
    private partial void LogNotEmailed(Guid candidateId, string failure);
}
