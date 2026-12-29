using CoreSuite.SharedKernel;
using CoreSuite.Modules.Identity.Platform.Deletion;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Platform.ListTenants;

/// <summary>
/// Lists every company, newest first, with the number of its active members and whether it has access now (AC-34.9). Nothing about the
/// people employed there: the platform reads identity rows only.
/// </summary>
public sealed class ListTenantsHandler(IdentityDbContext db, ITenantDirectory directory)
{
    public async Task<IReadOnlyList<TenantListItem>> HandleAsync(CancellationToken ct)
    {
        var tenants = await db.Tenants.AsNoTracking().OrderByDescending(tenant => tenant.CreatedAt).ThenBy(tenant => tenant.Id).ToListAsync(ct);
        var members = await db.TenantMembers.GroupBy(member => member.TenantId).Select(group => new { TenantId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.TenantId, row => row.Count, ct);
        var open = (await directory.ListIdsWithAccessAsync(ct)).ToHashSet();
        var deletions = await db.ScheduledDeletionsAsync([.. tenants.Select(tenant => tenant.Id)], ct);
        return [.. tenants.Select(tenant =>
        {
            var deletion = deletions.GetValueOrDefault(tenant.Id);
            return new TenantListItem(
                tenant.Id, tenant.Name, tenant.Status, open.Contains(tenant.Id), tenant.ExpiresOn(), tenant.CreatedAt,
                members.GetValueOrDefault(tenant.Id), tenant.Version, deletion?.ShownDueAt, deletion?.HeldAt is not null);
        })];
    }
}
