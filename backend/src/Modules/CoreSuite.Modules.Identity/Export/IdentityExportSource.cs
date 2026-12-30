using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Export;

/// <summary>
/// The company, its members, roles, invitations and their history. <c>identity</c> has no row-level security, so the tenant
/// condition in each query is the only guard. The rows are few and read once, so both files of a table hold the same.
/// </summary>
public sealed class IdentityExportSource(IdentityDbContext db) : ITenantExportSource
{
    private const string Operator = "CoreSuite administrator";

    public IReadOnlyList<string> LeftOut => IdentityExportCatalogue.LeftOutLines;

    public async Task<IReadOnlyList<ExportTable>> TablesAsync(string tenantId, CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == tenantId, ct);
        var members = await (
            from member in db.TenantMembers
            where member.TenantId == tenantId
            join user in db.Users on member.UserId equals user.Id
            orderby member.UserId
            select new { member.UserId, member.RoleId, member.CreatedAt, member.SiteLimited, member.SiteIds, user.Email }).ToListAsync(ct);
        var roles = await db.TenantRoles.AsNoTracking().Where(role => role.TenantId == tenantId).OrderBy(role => role.Id).ToListAsync(ct);
        var invitations = await db.TenantInvitations.AsNoTracking().Where(row => row.TenantId == tenantId).OrderBy(row => row.Id).ToListAsync(ct);
        var byPlatform = invitations.Where(row => row.ByPlatform).Select(row => row.Id).ToHashSet();
        var entries = (await db.AuditLogs.AsNoTracking().Where(row => row.TenantId == tenantId).OrderBy(row => row.Id).ToListAsync(ct))
            .Where(row => IdentityExportCatalogue.History.GetValueOrDefault(row.Action, HistoryTreatment.LeftOut) != HistoryTreatment.LeftOut)
            .ToList();

        // Everyone who is or was a member of this company, and nobody else: a member now, the one a change of members was
        // about, or the one who did what only a member can do.
        var everMembers = members.Select(member => member.UserId)
            .Concat(entries.Where(row => IsAboutAMember(row.Action)).Select(row => row.SubjectId).OfType<Guid>())
            .Concat(entries.Where(row => !OfThePlatform(row, byPlatform)).Select(row => row.UserId))
            .ToHashSet();
        var history = entries.Select(row => new { Row = row, ByOperator = ByOperator(row, byPlatform, everMembers) }).ToList();
        var ids = everMembers.ToList();
        var accounts = await db.Users.AsNoTracking().Where(user => ids.Contains(user.Id)).OrderBy(user => user.Id)
            .Select(user => new { user.Id, user.Email }).ToListAsync(ct);

        return
        [
            Table(IdentityExportCatalogue.Company,
                [[tenant.Id, tenant.Name, tenant.Status, tenant.ReplyTo, tenant.ExpiresAt, tenant.CreatedAt, tenant.UpdatedAt]]),
            Table(IdentityExportCatalogue.Members, members.Select(row => new object?[] { row.UserId, row.RoleId, row.CreatedAt, row.SiteLimited, row.SiteIds.ToList(), row.Email })),
            Table(IdentityExportCatalogue.Roles, roles.Select(RoleRow)),
            Table(IdentityExportCatalogue.Invitations, invitations.Select(row => new object?[]
            {
                row.Id, row.Email, row.RoleId, row.Status, row.ExpiresAt, row.ByPlatform ? Operator : row.InvitedBy, row.ByPlatform, row.CreatedAt,
                row.ByPlatform ? Operator : row.CreatedBy, row.UpdatedAt,
                row.ByPlatform ? OnlyAMember(row.UpdatedBy, everMembers) : row.UpdatedBy,
                row.SiteLimited, row.SiteIds.ToList(),
            })),
            Table(IdentityExportCatalogue.MemberHistory, history.Select(entry => new object?[]
            {
                entry.Row.Id, entry.Row.Action, entry.Row.OccurredAt, entry.Row.SubjectId, entry.ByOperator ? null : entry.Row.Note,
                entry.ByOperator ? Operator : entry.Row.UserId,
            })),
            Table(IdentityExportCatalogue.Accounts, accounts.Select(row => new object?[] { row.Id, row.Email })),
        ];
    }

    private static object?[] RoleRow(TenantRole role) =>
        [role.Id, role.Name, role.SystemKey, role.Permissions.Order().Select(PermissionNames.Of).ToList()];

    // What the platform did itself, and what happened to an invitation the platform made: the latter members can do too.
    private static bool OfThePlatform(AuditLog row, HashSet<Guid> platformInvitations) =>
        IdentityExportCatalogue.History[row.Action] == HistoryTreatment.ExportedWithoutActor
        || (row.Action is AuditAction.InvitationResent or AuditAction.InvitationRevoked && row.SubjectId is { } id && platformInvitations.Contains(id));

    // Not named: the platform's own actions, and whoever never was a member.
    private static bool ByOperator(AuditLog row, HashSet<Guid> platformInvitations, HashSet<Guid> everMembers) =>
        IdentityExportCatalogue.History[row.Action] == HistoryTreatment.ExportedWithoutActor
        || (OfThePlatform(row, platformInvitations) && !everMembers.Contains(row.UserId));

    private static string? OnlyAMember(string? userId, HashSet<Guid> everMembers) =>
        Guid.TryParse(userId, out var id) && everMembers.Contains(id) ? userId : null;

    private static bool IsAboutAMember(AuditAction action) =>
        action is AuditAction.MemberRemoved or AuditAction.MemberRoleChanged or AuditAction.TwoFactorReset or AuditAction.MemberSitesChanged;

    private static ExportTable Table(ExportTableSpec spec, IEnumerable<object?[]> rows)
    {
        var all = rows.ToList();
        return new ExportTable(spec, _ => all.ToAsyncEnumerable());
    }
}
