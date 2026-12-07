using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.GetAgreement;

/// <summary>What step 2 shows of the agreement: its terms, not the personal details merged into the PDF.</summary>
/// <param name="Title">The agreement's title (the contract template's title).</param>
/// <param name="JobRole">The job role.</param>
/// <param name="PayRate">NZD per hour.</param>
/// <param name="StartDate">The first working day.</param>
/// <param name="GeneratedAt">When the agreement was generated (UTC).</param>
public sealed record CandidateAgreementResponse(string Title, string JobRole, decimal PayRate, DateOnly StartDate, DateTimeOffset GeneratedAt);

public sealed class GetAgreementHandler(HrDbContext db)
{
    public async Task<Result<CandidateAgreementResponse>> HandleAsync(string token, CancellationToken ct)
    {
        var candidate = await db.FindCandidateByTokenAsync(token, ct);
        if (PortalAccess.AgreementDenial(candidate, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<CandidateAgreementResponse>(denial);
        }

        // By the candidate the token resolved to, never an id from the request.
        var agreement = await db.LoadAgreementAsync(candidate!.Id, ct);
        return agreement is null || candidate.PayRate is null || candidate.StartDate is null
            ? Result.Failure<CandidateAgreementResponse>(PortalErrors.NoAgreement)
            : Result.Success(new CandidateAgreementResponse(
                agreement.Title, candidate.PositionTitle, candidate.PayRate.Value, candidate.StartDate.Value, agreement.GeneratedAt));
    }
}
