using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Activity;

public sealed class RecentActivityHandler(HrDbContext db)
{
    public const int Limit = 20;

    public async Task<IReadOnlyList<ActivityItem>> HandleAsync(CancellationToken ct) =>
        // Projected in SQL so the free-text reason and the statuses are never read (AC-06.16: no personal data).
        await db.AuditLogs.AsNoTracking()
            .OrderByDescending(log => log.OccurredAt)
            .ThenByDescending(log => log.Id)
            .Take(Limit)
            .Select(log => new ActivityItem(log.OccurredAt, log.Actor, log.Action, log.EntityType, log.EntityId))
            .ToListAsync(ct);
}
