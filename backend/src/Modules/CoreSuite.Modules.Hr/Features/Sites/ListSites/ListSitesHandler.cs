using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Sites.ListSites;

public sealed class ListSitesHandler(HrDbContext db)
{
    /// <summary>All sites by name. Deactivated sites are left out unless explicitly asked for.</summary>
    public async Task<IReadOnlyList<SiteResponse>> HandleAsync(bool includeInactive, CancellationToken ct)
    {
        var sites = await db.Sites.AsNoTracking()
            .Where(site => includeInactive || site.IsActive)
            .OrderBy(site => site.Name)
            .ToListAsync(ct);

        return [.. sites.Select(SiteResponse.From)];
    }
}
