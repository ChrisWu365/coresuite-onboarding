using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Platform;

/// <summary>
/// The company row's lock for platform changes: raw <c>SELECT … FOR UPDATE</c> through <c>FromSql</c>, inside the caller's transaction,
/// before anything is read to decide (<c>docs/rules/01</c> §5). The tenant table has no tenant column: its key is the tenant.
/// </summary>
public static class PlatformLocks
{
    /// <summary>
    /// The company, locked (<c>FOR UPDATE</c>) and tracked; 404 for an unknown id, then 409 <c>tenant_stale</c> when <paramref name="version"/> is
    /// not the stored one. <c>xmin</c> is selected by name because <c>SELECT *</c> leaves out system columns (AC-34.13).
    /// </summary>
    public static async Task<Result<Tenant>> LockForChangeAsync(this IdentityDbContext db, string id, uint version, CancellationToken ct)
    {
        var tenant = (await db.Tenants.FromSql($"SELECT *, xmin FROM identity.tenants WHERE id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
        if (tenant is null)
        {
            return Result.Failure<Tenant>(PlatformErrors.TenantNotFound);
        }

        return tenant.Version == version ? Result.Success(tenant) : Result.Failure<Tenant>(PlatformErrors.TenantStale);
    }
}
