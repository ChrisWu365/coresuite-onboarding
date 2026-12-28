using CoreSuite.Modules.Hr.Features.Candidates;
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
                ? await db.Candidates.AsNoTracking().CountAsync(CandidateStages.NeedsYou(DateTimeOffset.UtcNow), ct)
                : null,
            member.Has(PermissionKey.EmailsRead)
                ? await db.EmailOutbox.AsNoTracking().CountAsync(item => item.Status == EmailOutboxStatus.Failed, ct)
                : null);
}
