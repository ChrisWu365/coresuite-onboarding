using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Platform;

/// <summary>An open Owner invitation of a company, locked, with the company and the role it offers.</summary>
public sealed record LockedOwnerInvitation(Tenant Tenant, TenantInvitation Invitation, TenantRole Role);

public static class PlatformOwnerInvitations
{
    /// <summary>
    /// For resend and revoke: lock the company row (<c>FOR NO KEY UPDATE</c>, the lock order of slice 33: tenant, then invitation) → 404 for an
    /// unknown company → find its open Owner invitation (404 without one) → lock it (<c>FOR UPDATE</c>) and read it again, so an acceptance that won
    /// the race is seen as what it is. A company with Owners has such an invitation too: a replacement (slice 42, AC-34.18).
    /// </summary>
    public static async Task<Result<LockedOwnerInvitation>> LockOpenAsync(this IdentityDbContext db, string tenantId, CancellationToken ct)
    {
        await db.LockTenantAsync(tenantId, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(row => row.Id == tenantId, ct);
        if (tenant is null)
        {
            return Result.Failure<LockedOwnerInvitation>(PlatformErrors.TenantNotFound);
        }

        var open = await db.OpenPlatformInvitationAsync(tenantId, ct);
        var locked = open is null ? null : await db.LockInvitationAsync(tenantId, open.Id, ct);
        var role = locked?.RoleId is { } roleId ? await db.RoleInTenantAsync(tenantId, roleId, ct) : null;
        return locked is null || role is null
            ? Result.Failure<LockedOwnerInvitation>(PlatformErrors.NoOwnerInvitation)
            : Result.Success(new LockedOwnerInvitation(tenant, locked, role));
    }
}
