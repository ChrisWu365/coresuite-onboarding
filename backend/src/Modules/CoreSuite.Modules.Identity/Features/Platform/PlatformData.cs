using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Platform.Deletion;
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
        var deletion = await db.TenantDeletions.AsNoTracking()
            .SingleOrDefaultAsync(row => row.TenantId == tenant.Id && row.Status == TenantDeletionStatus.Scheduled, ct);
        return new TenantDetail(
            tenant.Id, tenant.Name, tenant.Status, hasAccess, tenant.ExpiresOn(), tenant.CreatedAt, members, tenant.Version,
            tenant.AllowedStatuses(), await db.OwnerOfAsync(tenant.Id, now, ct), tenant.ReplyTo,
            deletion is null ? null : new TenantDeletionState(deletion.RequestedAt, deletion.DueAt, deletion.Reason, deletion.HeldAt is not null),
            tenant.Status != TenantStatus.Leaving && tenant.Id != DefaultTenant.Id);
    }

    /// <summary>An Owner exists, or an Owner invitation is open, or neither (AC-34.26). Every query names the tenant.</summary>
    public static async Task<OwnerState> OwnerOfAsync(this IdentityDbContext db, string tenantId, DateTimeOffset now, CancellationToken ct)
    {
        var kind = await db.CountOwnersAsync(tenantId, ct) > 0 ? OwnerKind.HasOwner : OwnerKind.None;
        var open = await db.OpenPlatformInvitationAsync(tenantId, ct);
        if (open is null)
        {
            return new OwnerState(kind, null, null, false);
        }

        // A replacement invitation (slice 42) is open next to the current Owners: the state stays HasOwner and carries the invitation.
        return new OwnerState(kind == OwnerKind.HasOwner ? kind : OwnerKind.Pending, open.Email, open.ExpiresAt, open.IsExpiredOn(now));
    }

    /// <summary>The sign-in addresses of the company's Owners, for the notice that a replacement was invited (AC-34.18).</summary>
    public static async Task<List<string>> OwnerEmailsAsync(this IdentityDbContext db, string tenantId, CancellationToken ct) =>
        await (from member in db.TenantMembers
               where member.TenantId == tenantId
               join role in db.TenantRoles on new { member.TenantId, member.RoleId } equals new { role.TenantId, RoleId = role.Id }
               where role.SystemKey == SystemRole.Owner
               join user in db.Users on member.UserId equals user.Id
               where user.Email != null
               orderby user.Email
               select user.Email!).AsNoTracking().ToListAsync(ct);

    /// <summary>
    /// The pending invitation the platform made for the company, expired or not; null when there is none. Invitations an Owner made for the Owner
    /// role are the company's business and never count here (AC-34.18); at most one exists (<see cref="TenantInvitation.PlatformInvitationIndex"/>).
    /// </summary>
    public static Task<TenantInvitation?> OpenPlatformInvitationAsync(this IdentityDbContext db, string tenantId, CancellationToken ct) =>
        (from invitation in db.TenantInvitations
         where invitation.TenantId == tenantId && invitation.Status == InvitationStatus.Pending && invitation.ByPlatform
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
