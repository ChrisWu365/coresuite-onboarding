using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.AttentionCounts;

/// <summary>The sidebar badges. A count is <c>null</c>, and not queried, when the member may not read its area (AC-31.10).</summary>
public sealed class AttentionCountsHandler(HrDbContext db, ICurrentMember member)
{
    public async Task<AttentionCountsResponse> HandleAsync(CancellationToken ct) =>
        new(
            member.Has(PermissionKey.CandidatesRead)
                ? await db.Candidates.AsNoTracking().CountAsync(candidate => candidate.Status == CandidateStatus.PendingReview, ct)
                : null,
            member.Has(PermissionKey.EmailsRead)
                ? await db.EmailOutbox.AsNoTracking().CountAsync(item => item.Status == EmailOutboxStatus.Failed, ct)
                : null);
}
