using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Members;

/// <summary>
/// Row locks of the members slice, raw <c>SELECT … FOR …</c> through <c>FromSql</c> as the <c>hr</c> locks are (<c>docs/rules/01</c> §5).
/// Identity tables have no row-level security, so each statement names the tenant itself, inside the statement (<c>TenantSourceRules</c>).
/// A request locks its rows first and reads after, inside one transaction; the lock order is tenant, then invitation.
/// </summary>
public static class MemberLocks
{
    /// <summary>
    /// Serialises every change that could remove an Owner: the owners are counted only after this lock, so two owners demoting
    /// each other at the same moment cannot both pass the count (AC-33.17). The row's key never changes, so the lock is the weaker
    /// <c>FOR NO KEY UPDATE</c>, which does not block the foreign-key checks of unrelated inserts (a new member or invitation of this tenant).
    /// </summary>
    public static async Task LockTenantAsync(this IdentityDbContext db, string tenantId, CancellationToken ct) =>
        // Materialized and not tracked: the statement runs as written, and the row is only locked, never changed.
        _ = await db.Tenants.FromSql($"SELECT *, xmin FROM identity.tenants WHERE id = {tenantId} FOR NO KEY UPDATE").AsNoTracking().ToListAsync(ct);

    /// <summary>The invitation of this tenant, locked (<c>FOR UPDATE</c>) and loaded; null when there is none (also for another tenant's id).</summary>
    public static async Task<TenantInvitation?> LockInvitationAsync(this IdentityDbContext db, string tenantId, Guid id, CancellationToken ct) =>
        (await db.TenantInvitations.FromSql($"SELECT * FROM identity.tenant_invitations WHERE tenant_id = {tenantId} AND id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// The invitation behind a link's token hash, locked and loaded, for the acceptance; null for an unknown token. The one statement
    /// on an identity tenant table without a tenant condition: the hash is unique across the installation and is how the tenant is
    /// found (like the portal-link lookup of <c>hr</c>), and <c>TenantSourceRules</c> accepts exactly this key.
    /// </summary>
    public static async Task<TenantInvitation?> LockInvitationByTokenAsync(this IdentityDbContext db, string tokenHash, CancellationToken ct) =>
        (await db.TenantInvitations.FromSql($"SELECT * FROM identity.tenant_invitations WHERE token_hash = {tokenHash} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
}
