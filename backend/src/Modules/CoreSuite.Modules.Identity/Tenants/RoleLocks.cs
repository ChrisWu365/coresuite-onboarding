using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// Row locks of the roles, raw <c>SELECT … FOR …</c> naming the tenant itself (<c>docs/rules/01</c> §5). The lock order is tenant,
/// then role. A request that resends or revokes an invitation takes <b>no</b> role lock: a deletion goes role, then the final
/// invitations, so a role lock there could deadlock.
/// </summary>
public static class RoleLocks
{
    /// <summary>For an edit: edits of one role run one after the other, while invitations offering it and memberships go on.</summary>
    public static async Task<TenantRole?> LockRoleForEditAsync(this IdentityDbContext db, string tenantId, Guid id, CancellationToken ct) =>
        (await db.TenantRoles.FromSql($"SELECT *, xmin FROM identity.tenant_roles WHERE tenant_id = {tenantId} AND id = {id} FOR NO KEY UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// For a deletion: <c>FOR UPDATE</c> waits for everyone who is giving the role, and stops the foreign-key check of a new
    /// member (an acceptance), so the use counted afterwards stays true until the commit (AC-35.10).
    /// </summary>
    public static async Task<TenantRole?> LockRoleForDeletionAsync(this IdentityDbContext db, string tenantId, Guid id, CancellationToken ct) =>
        (await db.TenantRoles.FromSql($"SELECT *, xmin FROM identity.tenant_roles WHERE tenant_id = {tenantId} AND id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>For giving the role: it cannot be deleted before the caller's transaction ends; null when it is gone already.</summary>
    public static async Task<TenantRole?> LockRoleForUseAsync(this IdentityDbContext db, string tenantId, Guid id, CancellationToken ct) =>
        (await db.TenantRoles.FromSql($"SELECT *, xmin FROM identity.tenant_roles WHERE tenant_id = {tenantId} AND id = {id} FOR KEY SHARE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
}
