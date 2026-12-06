using System.Globalization;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>Turns a freshly issued token into the submission link and, when asked, emails it to the candidate.</summary>
public sealed partial class CandidateLinkService(IConfiguration configuration, IEmailSender emailSender, ILogger<CandidateLinkService> logger)
{
    // Production always sets App:PublicUrl (checked at startup); the fallback is the Vite dev server.
    internal const string DevelopmentPublicUrl = "http://localhost:5173";

    public async Task<CandidateLinkResponse> BuildAsync(Candidate candidate, string token, bool sendEmail, CancellationToken ct)
    {
        var publicUrl = configuration["App:PublicUrl"]?.TrimEnd('/');
        var submissionUrl = $"{(string.IsNullOrWhiteSpace(publicUrl) ? DevelopmentPublicUrl : publicUrl)}/apply/{token}";
        var emailSent = sendEmail && await TrySendAsync(candidate, submissionUrl, ct);

        return new CandidateLinkResponse(CandidateSummary.From(candidate), submissionUrl, candidate.TokenExpiresAt, emailSent);
    }

    private async Task<bool> TrySendAsync(Candidate candidate, string submissionUrl, CancellationToken ct)
    {
        var expires = candidate.TokenExpiresAt.ToString("d MMMM yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture);
        var body = $"""
            Hello {candidate.FullName},

            Please complete your details for the position "{candidate.PositionTitle}" using this personal link:

            {submissionUrl}

            The link expires on {expires}. Do not share it with anyone.
            """;

        try
        {
            await emailSender.SendAsync(candidate.Email, "Please complete your candidate details", body, ct);
            return true;
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // Email is a convenience: the candidate is already saved and the admin can copy the link from the
            // response, so a mail failure (or email not being configured) must not fail the request.
            // Only the exception type is logged: Resend error responses can echo the recipient address, which
            // would put an email that is encrypted at rest into the log in plain text.
            LogNotEmailed(candidate.Id, exception.GetType().Name);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The submission link for candidate {CandidateId} was not emailed ({Failure}).")]
    private partial void LogNotEmailed(Guid candidateId, string failure);
}
