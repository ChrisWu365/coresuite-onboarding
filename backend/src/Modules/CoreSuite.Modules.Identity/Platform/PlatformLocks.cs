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
    /// <summary>As <see cref="LockForChangeAsync"/>, and 409 <c>tenant_leaving</c> for a company that is waiting to be deleted.</summary>
    public static async Task<Result<Tenant>> LockForEditAsync(this IdentityDbContext db, string id, uint version, CancellationToken ct)
    {
        var locked = await db.LockForChangeAsync(id, version, ct);
        return locked.IsSuccess && locked.Value.LeavingRefusal() is { } refused ? Result.Failure<Tenant>(refused) : locked;
    }

    /// <summary>The one check of the platform changes, made after the company row is locked: nothing of a leaving company changes (AC-60.8).</summary>
    public static Error? LeavingRefusal(this Tenant tenant) => tenant.Status == TenantStatus.Leaving ? PlatformErrors.TenantLeaving : null;

    /// <summary>
    /// For a write about a company that may run while it is leaving: <c>FOR KEY SHARE</c>, before any other lock. False when the company
    /// has been deleted meanwhile (the lock waited for it), so nothing may be written.
    /// </summary>
    public static async Task<bool> LockCompanyForWriteAsync(this IdentityDbContext db, string id, CancellationToken ct) =>
        (await db.Tenants.FromSql($"SELECT *, xmin FROM identity.tenants WHERE id = {id} FOR KEY SHARE").AsNoTracking().ToListAsync(ct)).Count > 0;

    /// <summary>The company row for its deletion: every change and writer of the company waits; null when it is gone.</summary>
    public static async Task<Tenant?> LockCompanyForDeletionAsync(this IdentityDbContext db, string id, CancellationToken ct) =>
        (await db.Tenants.FromSql($"SELECT *, xmin FROM identity.tenants WHERE id = {id} FOR UPDATE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();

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
