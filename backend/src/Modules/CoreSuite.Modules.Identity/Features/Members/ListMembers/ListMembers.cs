using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Members.ListMembers;

/// <summary>The Members page in one answer: members, open invitations and the roles with what the caller may give (AC-33.15).</summary>
public sealed class ListMembersHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time, ISiteDirectory sites)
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
            select new { Member = member, Email = user.Email ?? string.Empty, Role = role }).AsNoTracking().ToListAsync(ct);
        var invitations = await (
            from invitation in db.TenantInvitations
            where invitation.TenantId == tenantId && invitation.Status == InvitationStatus.Pending
            join role in db.TenantRoles on new { invitation.TenantId, invitation.RoleId } equals new { role.TenantId, RoleId = (Guid?)role.Id }
            join inviter in db.Users on invitation.InvitedBy equals inviter.Id into inviters
            from inviter in inviters.DefaultIfEmpty()
            orderby invitation.CreatedAt descending, invitation.Email
            select new { Invitation = invitation, RoleId = role.Id, RoleName = role.Name, InvitedBy = inviter.Email }).AsNoTracking().ToListAsync(ct);

        // Choosing sites needs all of them; reading the page needs only the names it shows.
        var chooses = callerRole is not null
            && (callerRole.Permissions.Contains(PermissionKey.MembersInvite) || callerRole.Permissions.Contains(PermissionKey.MembersManage));
        var named = members.SelectMany(row => row.Member.SiteIds).Concat(invitations.SelectMany(row => row.Invitation.SiteIds)).ToHashSet();
        var shown = (await sites.ListAsync(ct)).Where(site => chooses || named.Contains(site.Id));

        return new MembersResponse(
            [.. members.Select(row => MembersData.ToResponse(row.Member, row.Email, row.Role, caller, callerRole))],
            [.. invitations.Select(row => new InvitationResponse(
                row.Invitation.Id, row.Invitation.Email, row.RoleId, row.RoleName, row.InvitedBy ?? string.Empty,
                row.Invitation.ExpiresAt, row.Invitation.IsExpiredOn(now), row.Invitation.SiteLimited, row.Invitation.SiteIds))],
            [.. roles.InDisplayOrder().Select(role => new MemberRoleResponse(
                role.Id, role.Name, callerRole is not null && MemberRules.CanGive(callerRole, role), role.SystemKey != SystemRole.Owner,
                [.. SiteLimitRules.Effective(role.Permissions, siteLimited: true).Order()]))],
            [.. shown.Select(site => new SiteChoice(site.Id, site.Name, site.IsActive))]);
    }
}
