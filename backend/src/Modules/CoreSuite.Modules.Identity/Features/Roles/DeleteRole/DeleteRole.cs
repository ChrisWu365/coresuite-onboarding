using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Roles.DeleteRole;

/// <summary>
/// Delete a custom role that no member and no pending invitation uses (AC-35.9). The role is locked before its use is counted,
/// so an invitation or a change of role at the same moment either committed before (the role is in use) or finds no role (AC-35.10).
/// Accepted and revoked invitations lose their role; the history keeps its name.
/// </summary>
public sealed class DeleteRoleHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<Result> HandleAsync(Guid id, CancellationToken ct)
    {
        var tenantId = current.TenantId;
        var actor = Guid.Parse(currentUser.RequireUserId());
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var locked = await db.LockForChangeAsync(tenantId, actor, id, version: null, ct);
        if (locked.IsFailure)
        {
            return Result.Failure(locked.Error);
        }

        var (members, pending) = await db.RoleUsageAsync(tenantId, id, ct);
        if (members > 0 || pending > 0)
        {
            return Result.Failure(RolesErrors.InUse(members, pending));
        }

        await db.TenantInvitations
            .Where(invitation => invitation.TenantId == tenantId && invitation.RoleId == id && invitation.Status != InvitationStatus.Pending)
            .ExecuteUpdateAsync(update => update.SetProperty(invitation => invitation.RoleId, (Guid?)null), ct);
        var role = locked.Value.Role;
        db.TenantRoles.Remove(role);
        db.Record(actor, tenantId, AuditAction.RoleDeleted, id, time.GetUtcNow(), role.Name);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success();
    }
}
