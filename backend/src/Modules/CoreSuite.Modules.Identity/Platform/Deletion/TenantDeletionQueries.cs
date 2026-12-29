using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

internal static class TenantDeletionQueries
{
    /// <summary>The waiting request of each of the named companies that has one.</summary>
    public static Task<Dictionary<string, TenantDeletion>> ScheduledDeletionsAsync(
        this IdentityDbContext db, IReadOnlyList<string> tenantIds, CancellationToken ct) =>
        db.TenantDeletions.AsNoTracking()
            .Where(deletion => deletion.Status == TenantDeletionStatus.Scheduled && tenantIds.Contains(deletion.TenantId))
            .ToDictionaryAsync(deletion => deletion.TenantId, ct);
}
