using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Members;

/// <summary>
/// Reads and writes every members slice shares. Identity tables carry no row-level security, so each query names the tenant
/// itself; a role is always read together with its tenant for the same reason.
/// </summary>
public static class MembersData
{
    /// <summary>The role the user holds in the tenant, read now (never from the token); null for a non-member.</summary>
    public static Task<TenantRole?> RoleOfAsync(this IdentityDbContext db, string tenantId, Guid userId, CancellationToken ct) =>
        (from member in db.TenantMembers
         where member.TenantId == tenantId && member.UserId == userId
         join role in db.TenantRoles on new { member.TenantId, member.RoleId } equals new { role.TenantId, RoleId = role.Id }
         select role).AsNoTracking().SingleOrDefaultAsync(ct);

    public static Task<TenantRole?> RoleInTenantAsync(this IdentityDbContext db, string tenantId, Guid roleId, CancellationToken ct) =>
        db.TenantRoles.AsNoTracking().SingleOrDefaultAsync(role => role.TenantId == tenantId && role.Id == roleId, ct);

    public static Task<int> CountOwnersAsync(this IdentityDbContext db, string tenantId, CancellationToken ct) =>
        (from member in db.TenantMembers
         where member.TenantId == tenantId
         join role in db.TenantRoles on new { member.TenantId, member.RoleId } equals new { role.TenantId, RoleId = role.Id }
         where role.SystemKey == SystemRole.Owner
         select member.UserId).CountAsync(ct);

    public static Task<bool> IsMemberByEmailAsync(this IdentityDbContext db, string tenantId, string normalizedEmail, CancellationToken ct) =>
        (from member in db.TenantMembers
         where member.TenantId == tenantId
         join user in db.Users on member.UserId equals user.Id
         where user.NormalizedEmail == normalizedEmail
         select member.UserId).AnyAsync(ct);

    /// <summary>One history row for the actor, the tenant and the subject (a member's user id, an invitation id or a role id), added to the caller's save.</summary>
    public static void Record(this IdentityDbContext db, Guid actor, string tenantId, AuditAction action, Guid subject, DateTimeOffset now, string? note = null) =>
        db.AuditLogs.Add(AuditLog.Create(actor, action, now, tenantId, subject, note));

    public static async Task<InvitationResponse> ToResponseAsync(this IdentityDbContext db, TenantInvitation invitation, TenantRole role, DateTimeOffset now, CancellationToken ct)
    {
        var invitedBy = await db.Users.AsNoTracking().Where(user => user.Id == invitation.InvitedBy).Select(user => user.Email).SingleOrDefaultAsync(ct);
        return new InvitationResponse(invitation.Id, invitation.Email, role.Id, role.Name, invitedBy ?? string.Empty, invitation.ExpiresAt, invitation.IsExpiredOn(now));
    }

    public static MemberResponse ToResponse(Guid userId, string email, TenantRole role, DateTimeOffset since, Guid caller, TenantRole? callerRole) =>
        new(userId, email, role.Id, role.Name, role.SystemKey == SystemRole.Owner, since, userId == caller,
            callerRole is not null && MemberRules.CanTouch(callerRole, role));
}
