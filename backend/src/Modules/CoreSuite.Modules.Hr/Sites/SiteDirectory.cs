using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Sites;

internal sealed class SiteDirectory(HrDbContext db) : ISiteDirectory
{
    public async Task<IReadOnlyList<SiteEntry>> ListAsync(CancellationToken cancellationToken) =>
        await db.Sites.AsNoTracking().OrderBy(site => site.Name).ThenBy(site => site.Id)
            .Select(site => new SiteEntry(site.Id, site.Name, site.IsActive)).ToListAsync(cancellationToken);
}
