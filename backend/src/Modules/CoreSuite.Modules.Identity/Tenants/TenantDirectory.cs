using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>Reads the tenant ids from <c>identity.tenants</c>, oldest first, so the order of work is the same on every run.</summary>
public sealed class TenantDirectory(IdentityDbContext db) : ITenantDirectory
{
    public async Task<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken) =>
        await db.Tenants.AsNoTracking().OrderBy(tenant => tenant.CreatedAt).ThenBy(tenant => tenant.Id).Select(tenant => tenant.Id).ToListAsync(cancellationToken);
}
