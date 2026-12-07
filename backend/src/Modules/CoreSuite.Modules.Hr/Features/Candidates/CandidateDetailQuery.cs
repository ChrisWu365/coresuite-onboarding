using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates;

internal static class CandidateDetailQuery
{
    /// <summary>
    /// The candidate with its full history, oldest entry first, and the metadata of its documents. Shared by the
    /// detail endpoint and the review decisions, which answer with the same read-back.
    /// </summary>
    public static async Task<Result<CandidateDetail>> LoadCandidateDetailAsync(this HrDbContext db, Guid id, CancellationToken ct)
    {
        var candidate = await db.Candidates.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (candidate is null)
        {
            return Result.Failure<CandidateDetail>(CandidateErrors.NotFound);
        }

        var history = await db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == AuditLog.CandidateEntity && log.EntityId == id)
            .OrderBy(log => log.OccurredAt)
            .ThenBy(log => log.Id)
            .ToListAsync(ct);

        return Result.Success(CandidateDetail.From(
            candidate, history, await db.ListCandidateDocumentsAsync(id, ct), await db.LoadAgreementInfoAsync(candidate, ct)));
    }
}
