using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Members;

/// <summary>An invitation locked for resend or revoke, with the role it offers.</summary>
public sealed record LockedInvitation(TenantInvitation Invitation, TenantRole Role);

public static class InvitationAccess
{
    /// <summary>
    /// Locks the invitation of this tenant (404 for another tenant's id), then checks, with the caller read after the lock, that
    /// they still hold <c>members.invite</c> and may give the offered role: an Admin cannot withdraw or renew an Owner's offer.
    /// </summary>
    public static async Task<Result<LockedInvitation>> LockForActionAsync(this IdentityDbContext db, string tenantId, Guid actor, Guid id, CancellationToken ct)
    {
        var invitation = await db.LockInvitationAsync(tenantId, id, ct);
        if (invitation is null)
        {
            return Result.Failure<LockedInvitation>(MembersErrors.InvitationNotFound);
        }

        var caller = await db.RoleOfAsync(tenantId, actor, ct);
        if (caller is null || !caller.Permissions.Contains(PermissionKey.MembersInvite))
        {
            return Result.Failure<LockedInvitation>(MembersErrors.RoleNotAllowed);
        }

        // Only an accepted or revoked invitation loses its role, when the role is deleted (AC-35.20).
        if (invitation.RoleId is not { } roleId)
        {
            return Result.Failure<LockedInvitation>(TenantInvitation.NotPending);
        }

        var role = await db.RoleInTenantAsync(tenantId, roleId, ct);
        return role is null || !MemberRules.CanGive(caller, role)
            ? Result.Failure<LockedInvitation>(MembersErrors.RoleNotAllowed)
            : Result.Success(new LockedInvitation(invitation, role));
    }
}
