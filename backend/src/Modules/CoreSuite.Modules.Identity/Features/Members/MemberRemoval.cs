using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Members;

/// <summary>
/// Removing a member and leaving are one operation (a member removing themselves is leaving), shared by both slices. Lock the
/// tenant row → read the caller and the member now → refuse → delete → history → commit. The owners are counted only after the
/// lock, so two owners removing or demoting each other at the same moment cannot both pass (AC-33.17).
/// </summary>
public static class MemberRemoval
{
    public static async Task<Result> RemoveAsync(IdentityDbContext db, TimeProvider time, string tenantId, Guid actor, Guid target, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockTenantAsync(tenantId, ct);

        var leaving = actor == target;
        var caller = await db.RoleOfAsync(tenantId, actor, ct);
        // Leaving needs no permission; removing someone else needs the one the request had at its start, read again here.
        if (caller is null || (!leaving && !caller.Permissions.Contains(PermissionKey.MembersManage)))
        {
            return Result.Failure(MembersErrors.RoleNotAllowed);
        }

        var membership = await db.TenantMembers.SingleOrDefaultAsync(row => row.TenantId == tenantId && row.UserId == target, ct);
        var role = membership is null ? null : await db.RoleInTenantAsync(tenantId, membership.RoleId, ct);
        if (membership is null || role is null)
        {
            return Result.Failure(MembersErrors.MemberNotFound);
        }

        if (!leaving && !MemberRules.CanTouch(caller, role))
        {
            return Result.Failure(MembersErrors.RoleNotAllowed);
        }

        if (role.SystemKey == Tenants.SystemRole.Owner && await db.CountOwnersAsync(tenantId, ct) <= 1)
        {
            return Result.Failure(MembersErrors.LastOwner);
        }

        db.TenantMembers.Remove(membership);
        db.Record(actor, tenantId, leaving ? AuditAction.MemberLeft : AuditAction.MemberRemoved, target, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success();
    }
}
