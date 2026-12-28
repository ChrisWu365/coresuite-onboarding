using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;

public sealed class ListCandidatesHandler(HrDbContext db)
{
    /// <summary>All candidates, newest first, optionally only those in one status.</summary>
    public async Task<IReadOnlyList<CandidateSummary>> HandleAsync(CandidateStatus? status, CancellationToken ct)
    {
        // Ids are version 7 GUIDs (time-ordered), which settles the order of rows created in the same instant.
        var candidates = await db.Candidates.AsNoTracking()
            .Where(candidate => status == null || candidate.Status == status)
            .OrderByDescending(candidate => candidate.CreatedAt)
            .ThenByDescending(candidate => candidate.Id)
            .ToListAsync(ct);

        return CandidateStages.Summarise(candidates, DateTimeOffset.UtcNow);
    }
}
