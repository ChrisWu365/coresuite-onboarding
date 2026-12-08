using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.GetInduction;

/// <summary>Step 3: the candidate's locked versions with their quiz questions (never the correct options).</summary>
public sealed class GetInductionHandler(HrDbContext db)
{
    public async Task<Result<InductionResponse>> HandleAsync(string token, CancellationToken ct)
    {
        var candidate = await db.FindCandidateByTokenAsync(token, ct);
        if (PortalAccess.InductionDenial(candidate, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<InductionResponse>(denial);
        }

        // Rows come from the candidate the token resolved to, never from an id in the request.
        var items = (await db.LoadLockedAsync(candidate!.Id, track: false, ct)).Select(row => row.ToItem()).ToList();
        // With no locked versions there is nothing left to do but sign (AC-16.9).
        return Result.Success(new InductionResponse(items, items.All(item => item.Completed)));
    }
}
