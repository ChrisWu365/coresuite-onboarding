using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Identity.Features.Platform;

/// <summary>What the platform slices share: the answer built from a company, the name rule and the history row.</summary>
public static class PlatformData
{
    public const string NameIndex = "ux_tenants_name_lower";

    public static DateOnly? ExpiresOn(this Tenant tenant) => tenant.ExpiresAt is { } end ? NzCalendar.LastDayWith(end) : null;

    /// <summary>The company as the page shows it. Access comes from the tenant directory, the one place that applies the access rule.</summary>
    public static async Task<TenantDetail> ToDetailAsync(this IdentityDbContext db, Tenant tenant, ITenantDirectory directory, DateTimeOffset now, CancellationToken ct)
    {
        var hasAccess = (await directory.ListIdsWithAccessAsync(ct)).Contains(tenant.Id);
        var members = await db.TenantMembers.CountAsync(member => member.TenantId == tenant.Id, ct);
        return new TenantDetail(
            tenant.Id, tenant.Name, tenant.Status, hasAccess, tenant.ExpiresOn(), tenant.CreatedAt, members, tenant.Version,
            tenant.AllowedStatuses(), await db.OwnerOfAsync(tenant.Id, now, ct));
    }

    /// <summary>An Owner exists, or an Owner invitation is open, or neither (AC-34.26). Every query names the tenant.</summary>
    public static async Task<OwnerState> OwnerOfAsync(this IdentityDbContext db, string tenantId, DateTimeOffset now, CancellationToken ct)
    {
        if (await db.CountOwnersAsync(tenantId, ct) > 0)
        {
            return new OwnerState(OwnerKind.HasOwner, null, null, false);
        }

        var open = await db.OpenOwnerInvitationAsync(tenantId, ct);
        return open is null ? new OwnerState(OwnerKind.None, null, null, false) : new OwnerState(OwnerKind.Pending, open.Email, open.ExpiresAt, open.IsExpiredOn(now));
    }

    /// <summary>The pending invitation for the Owner role of the company, expired or not; null when there is none.</summary>
    public static Task<TenantInvitation?> OpenOwnerInvitationAsync(this IdentityDbContext db, string tenantId, CancellationToken ct) =>
        (from invitation in db.TenantInvitations
         where invitation.TenantId == tenantId && invitation.Status == InvitationStatus.Pending
         join role in db.TenantRoles on new { invitation.TenantId, invitation.RoleId } equals new { role.TenantId, RoleId = role.Id }
         where role.SystemKey == SystemRole.Owner
         select invitation).AsNoTracking().SingleOrDefaultAsync(ct);

    /// <summary>True when another company (not <paramref name="exceptId"/>) has this name, ignoring case; the unique index is the final word.</summary>
    public static Task<bool> NameInUseAsync(this IdentityDbContext db, string name, string? exceptId, CancellationToken ct) =>
        db.Tenants.AnyAsync(tenant => tenant.Id != exceptId && EF.Functions.ILike(tenant.Name, EscapeLike(name), "\\"), ct);

    // ILike reads % and _ as wildcards: a name with them must match literally, or "A_B" would take "AxB" as used.
    private static string EscapeLike(string text) => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    public static bool IsNameIndexViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: NameIndex };

    /// <summary>One history row of the platform administrator about a company, added to the caller's save (AC-34.14).</summary>
    public static void RecordPlatform(this IdentityDbContext db, Guid actor, string tenantId, AuditAction action, DateTimeOffset now, string? note = null, Guid? subject = null) =>
        db.AuditLogs.Add(AuditLog.Create(actor, action, now, tenantId, subject, note is { Length: > AuditLog.NoteMaxLength } ? note[..AuditLog.NoteMaxLength] : note));
}
