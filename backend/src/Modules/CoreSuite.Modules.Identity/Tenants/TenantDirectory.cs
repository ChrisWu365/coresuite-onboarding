using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// Reads the tenant ids from <c>identity.tenants</c>, oldest first, so the order of work is the same on every run. The few
/// rows are read and filtered in memory with <see cref="Tenant.IsOpenOn"/>, the one access rule.
/// </summary>
public sealed class TenantDirectory(IdentityDbContext db) : ITenantDirectory
{
    public async Task<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken) =>
        await db.Tenants.AsNoTracking().OrderBy(tenant => tenant.CreatedAt).ThenBy(tenant => tenant.Id).Select(tenant => tenant.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> ListIdsWithAccessAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var tenants = await db.Tenants.AsNoTracking().OrderBy(tenant => tenant.CreatedAt).ThenBy(tenant => tenant.Id).ToListAsync(cancellationToken);
        return [.. tenants.Where(tenant => tenant.IsOpenOn(now)).Select(tenant => tenant.Id)];
    }

    public async Task<TenantMailProfile?> GetMailProfileAsync(string tenantId, CancellationToken cancellationToken) =>
        await db.Tenants.AsNoTracking().Where(tenant => tenant.Id == tenantId)
            .Select(tenant => new TenantMailProfile(tenant.Name, tenant.ReplyTo)).SingleOrDefaultAsync(cancellationToken);
}
