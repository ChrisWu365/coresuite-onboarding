using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.AttentionCounts;

public sealed class AttentionCountsHandler(HrDbContext db)
{
    public async Task<AttentionCountsResponse> HandleAsync(CancellationToken ct) =>
        new(
            await db.Candidates.AsNoTracking().CountAsync(candidate => candidate.Status == CandidateStatus.PendingReview, ct),
            await db.EmailOutbox.AsNoTracking().CountAsync(item => item.Status == EmailOutboxStatus.Failed, ct));
}
