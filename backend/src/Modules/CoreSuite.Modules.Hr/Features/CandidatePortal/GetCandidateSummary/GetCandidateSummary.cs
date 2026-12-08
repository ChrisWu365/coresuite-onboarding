using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;

public static class CandidateSummaryErrors
{
    /// <summary>The candidate can still edit, so the form, not the summary, is what they should open.</summary>
    internal static readonly Error NotFinished = new(
        ErrorKind.Conflict, "not_finished", "Your details have not been submitted yet.");
}

public sealed class GetCandidateSummaryHandler(HrDbContext db)
{
    public async Task<Result<CandidateSummaryResponse>> HandleAsync(string token, CancellationToken ct)
    {
        var candidate = await db.FindCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        var denial = PortalAccess.Denial(candidate, now);
        if (denial is null)
        {
            return Result.Failure<CandidateSummaryResponse>(CandidateSummaryErrors.NotFinished);
        }

        // "Locked" is the finished state. After its expiry the link shows nothing, as before this summary existed.
        if (denial != PortalErrors.Locked || candidate!.IsTokenExpired(now))
        {
            return Result.Failure<CandidateSummaryResponse>(denial);
        }

        // Documents are looked up by the id of the candidate the token resolved to, never by an id from the request.
        var documents = await db.ListCandidateDocumentsAsync(candidate.Id, ct);
        var signed = await db.ContractSignatures.AnyAsync(signature => signature.CandidateId == candidate.Id, ct);
        var inducted = await db.HsInductions.AnyAsync(induction => induction.CandidateId == candidate.Id, ct);
        return Result.Success(CandidateSummaryResponse.From(candidate, documents, signed, inducted));
    }
}
