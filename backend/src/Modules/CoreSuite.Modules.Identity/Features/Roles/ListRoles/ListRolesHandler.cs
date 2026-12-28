using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Roles.ListRoles;

/// <summary>The Roles page in one answer: the roles with their use, and the permission rules (AC-35.1).</summary>
public sealed class ListRolesHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser)
{
    public async Task<RolesResponse> HandleAsync(CancellationToken ct)
    {
        var tenantId = current.TenantId;
        var callerRole = await db.RoleOfAsync(tenantId, Guid.Parse(currentUser.RequireUserId()), ct);
        var caller = callerRole?.Permissions ?? new HashSet<PermissionKey>();

        var roles = await db.TenantRoles.AsNoTracking().Where(role => role.TenantId == tenantId).ToListAsync(ct);
        var members = await db.TenantMembers.Where(member => member.TenantId == tenantId)
            .GroupBy(member => member.RoleId).Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, ct);
        // A pending invitation always has a role (check constraint).
        var pending = await db.TenantInvitations.Where(invitation => invitation.TenantId == tenantId && invitation.Status == InvitationStatus.Pending)
            .GroupBy(invitation => invitation.RoleId!.Value).Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, ct);

        return new RolesResponse(
            [.. roles.InDisplayOrder().Select(role => RolesData.ToResponse(role, members.GetValueOrDefault(role.Id), pending.GetValueOrDefault(role.Id), caller))],
            [.. Enum.GetValues<PermissionKey>().Select(key => new PermissionInfo(key, PermissionRules.Includes(key), PermissionRules.Needs(key), caller.Contains(key)))]);
    }
}
