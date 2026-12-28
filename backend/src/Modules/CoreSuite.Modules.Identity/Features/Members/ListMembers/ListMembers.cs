using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Members.ListMembers;

/// <summary>The Members page in one answer: members, open invitations and the roles with what the caller may give (AC-33.15).</summary>
public sealed class ListMembersHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<MembersResponse> HandleAsync(CancellationToken ct)
    {
        var tenantId = current.TenantId;
        var caller = Guid.Parse(currentUser.RequireUserId());
        var now = time.GetUtcNow();
        var callerRole = await db.RoleOfAsync(tenantId, caller, ct);

        var roles = await db.TenantRoles.AsNoTracking().Where(role => role.TenantId == tenantId).ToListAsync(ct);
        var members = await (
            from member in db.TenantMembers
            where member.TenantId == tenantId
            join user in db.Users on member.UserId equals user.Id
            join role in db.TenantRoles on new { member.TenantId, member.RoleId } equals new { role.TenantId, RoleId = role.Id }
            orderby member.CreatedAt, user.Email
            select new { member.UserId, Email = user.Email ?? string.Empty, Role = role, member.CreatedAt }).AsNoTracking().ToListAsync(ct);
        var invitations = await (
            from invitation in db.TenantInvitations
            where invitation.TenantId == tenantId && invitation.Status == InvitationStatus.Pending
            join role in db.TenantRoles on new { invitation.TenantId, invitation.RoleId } equals new { role.TenantId, RoleId = (Guid?)role.Id }
            join inviter in db.Users on invitation.InvitedBy equals inviter.Id into inviters
            from inviter in inviters.DefaultIfEmpty()
            orderby invitation.CreatedAt descending, invitation.Email
            select new { Invitation = invitation, RoleId = role.Id, RoleName = role.Name, InvitedBy = inviter.Email }).AsNoTracking().ToListAsync(ct);

        return new MembersResponse(
            [.. members.Select(row => MembersData.ToResponse(row.UserId, row.Email, row.Role, row.CreatedAt, caller, callerRole))],
            [.. invitations.Select(row => new InvitationResponse(
                row.Invitation.Id, row.Invitation.Email, row.RoleId, row.RoleName, row.InvitedBy ?? string.Empty,
                row.Invitation.ExpiresAt, row.Invitation.IsExpiredOn(now)))],
            [.. roles.InDisplayOrder().Select(role => new MemberRoleResponse(role.Id, role.Name, callerRole is not null && MemberRules.CanGive(callerRole, role)))]);
    }
}
