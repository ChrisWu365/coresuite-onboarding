using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.ReviewQueue;

public sealed class ReviewQueueHandler(HrDbContext db)
{
    public async Task<ReviewQueueResponse> HandleAsync(CancellationToken ct)
    {
        // Oldest submission first (the longest wait is reviewed first); the version 7 id settles equal timestamps.
        var items = await db.Candidates.AsNoTracking()
            .Where(candidate => candidate.Status == CandidateStatus.Submitted || candidate.Status == CandidateStatus.PendingReview)
            .OrderBy(candidate => candidate.SubmittedAt)
            .ThenBy(candidate => candidate.Id)
            .Select(candidate => new ReviewQueueItem(candidate.Id, candidate.FullName, candidate.Status))
            .ToListAsync(ct);

        return new ReviewQueueResponse(items.Count, items);
    }
}
