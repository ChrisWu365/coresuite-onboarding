using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.GetCandidate;

public sealed class GetCandidateHandler(HrDbContext db)
{
    /// <summary>The candidate with its full history, oldest entry first, and the metadata of its documents.</summary>
    public async Task<Result<CandidateDetail>> HandleAsync(Guid id, CancellationToken ct)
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

        return Result.Success(CandidateDetail.From(candidate, history, await db.ListCandidateDocumentsAsync(id, ct)));
    }
}
