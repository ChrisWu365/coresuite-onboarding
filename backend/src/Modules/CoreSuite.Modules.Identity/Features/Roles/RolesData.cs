using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Identity.Features.Roles;

/// <summary>Reads and writes the roles slices share. Identity tables carry no row-level security, so each query names the tenant.</summary>
public static class RolesData
{
    /// <summary>What keeps a role from being deleted: its members and the pending invitations that offer it, expired or not.</summary>
    public static async Task<(int Members, int PendingInvitations)> RoleUsageAsync(this IdentityDbContext db, string tenantId, Guid roleId, CancellationToken ct) =>
        (await db.TenantMembers.CountAsync(member => member.TenantId == tenantId && member.RoleId == roleId, ct),
            await db.TenantInvitations.CountAsync(
                invitation => invitation.TenantId == tenantId && invitation.RoleId == roleId && invitation.Status == InvitationStatus.Pending, ct));

    public static RoleResponse ToResponse(TenantRole role, int members, int pendingInvitations, IReadOnlySet<PermissionKey> caller) => new(
        role.Id,
        role.Name,
        role.SystemKey is not null,
        [.. role.Permissions.Order()],
        members,
        pendingInvitations,
        role.SystemKey is null && role.Permissions.All(caller.Contains),
        role.Version);

    /// <summary>True when another role of the tenant has the name, ignoring case, as the unique index compares it.</summary>
    public static async Task<bool> RoleNameTakenAsync(this IdentityDbContext db, string tenantId, string name, Guid exceptId, CancellationToken ct) =>
        (await db.TenantRoles.FromSql($"SELECT *, xmin FROM identity.tenant_roles WHERE tenant_id = {tenantId} AND lower(name) = lower({name}) AND id <> {exceptId}")
            .AsNoTracking().ToListAsync(ct)).Count > 0;

    /// <summary>Saves; false when another request took the name between the check and this save.</summary>
    public static async Task<bool> SaveUnlessNameTakenAsync(this IdentityDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: TenantRole.UniqueNameIndex })
        {
            return false;
        }
    }
}
