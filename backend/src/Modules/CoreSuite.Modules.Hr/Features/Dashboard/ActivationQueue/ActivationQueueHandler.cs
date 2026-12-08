using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.ActivationQueue;

public sealed class ActivationQueueHandler(HrDbContext db)
{
    public async Task<ActivationQueueResponse> HandleAsync(CancellationToken ct)
    {
        // Oldest first by COALESCE(signed_at, updated_at): the declaration signature, or for a candidate moved to
        // ReadyForActivation by a data migration (it has no induction row) its last change, only to place it in the queue.
        // The version 7 id settles equal timestamps. The reported signed date is null when there was no signature.
        var items = await db.Candidates.AsNoTracking()
            .Where(candidate => candidate.Status == CandidateStatus.ReadyForActivation)
            .GroupJoin(db.HsInductions, candidate => candidate.Id, induction => induction.CandidateId, (candidate, inductions) => new { candidate, inductions })
            .SelectMany(pair => pair.inductions.DefaultIfEmpty(), (pair, induction) => new
            {
                pair.candidate.Id,
                pair.candidate.FullName,
                SignedAt = induction == null ? (DateTimeOffset?)null : induction.SignedAt,
                SortAt = induction == null ? pair.candidate.UpdatedAt : induction.SignedAt,
            })
            .OrderBy(row => row.SortAt)
            .ThenBy(row => row.Id)
            .ToListAsync(ct);

        var queue = items.Select(row => new ActivationQueueItem(row.Id, row.FullName, row.SignedAt)).ToList();
        return new ActivationQueueResponse(queue.Count, queue);
    }
}
