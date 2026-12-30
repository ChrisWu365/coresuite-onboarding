using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Me;

/// <summary>Builds the <see cref="MeResponse"/>: the token's facts plus the user's tenants with their role there, read from the database.</summary>
public sealed class GetMeHandler(IdentityDbContext db)
{
    public async Task<MeResponse> HandleAsync(string? userId, string email, CancellationToken cancellationToken)
    {
        IReadOnlyList<MeTenant> tenants = [];
        var isPlatformAdmin = false;
        if (Guid.TryParse(userId, out var user))
        {
            var rows = await (
                from member in db.TenantMembers
                where member.UserId == user
                join tenant in db.Tenants on member.TenantId equals tenant.Id
                join role in db.TenantRoles on new { member.TenantId, member.RoleId } equals new { role.TenantId, RoleId = role.Id }
                orderby tenant.Name, tenant.Id
                select new { tenant, role, member.SiteLimited, member.SiteIds }).AsNoTracking().ToListAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var deletions = await db.ScheduledDeletionsAsync([.. rows.Select(row => row.tenant.Id)], cancellationToken);
            tenants = [.. rows.Select(row =>
            {
                var deletion = deletions.GetValueOrDefault(row.tenant.Id);
                var permissions = SiteLimitRules.Effective(row.role.Permissions, row.SiteLimited);
                return new MeTenant(
                    row.tenant.Id,
                    row.tenant.Name,
                    row.tenant.Status,
                    row.tenant.IsOpenOn(now),
                    row.role.Name,
                    row.role.SystemKey == SystemRole.Owner,
                    [.. permissions.Order()],
                    deletion?.ShownDueAt,
                    deletion?.HeldAt is not null,
                    row.SiteLimited,
                    row.SiteIds.Length,
                    AccessVersion.Of(row.tenant.Id, permissions, row.SiteLimited, row.SiteIds));
            })];
            isPlatformAdmin = await db.PlatformAdmins.AnyAsync(admin => admin.UserId == user, cancellationToken);
        }

        return new MeResponse(userId ?? string.Empty, email, tenants, isPlatformAdmin);
    }
}
