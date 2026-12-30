using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>A tenant as shown to its member: id, name, status and whether work is allowed now.</summary>
/// <param name="Id">The tenant id, sent back in the <c>X-Tenant-Id</c> header.</param>
/// <param name="Name">The company name.</param>
/// <param name="Status">The tenant's status.</param>
/// <param name="HasAccess">False when the tenant is suspended or its expiry has passed.</param>
public sealed record TenantSummary(string Id, string Name, TenantStatus Status, bool HasAccess);

/// <summary>
/// The one place that decides whether a signed-in user may work in a tenant: a single query on membership and
/// tenant, read from the database on every request, then the tenant's status and expiry (<see cref="Tenant.IsOpenOn"/>).
/// A portal link has no user: <see cref="CheckPortalLinkAsync"/> decides the same rule for the tenant of a link.
/// </summary>
public sealed class TenantAccessGuard(IdentityDbContext db)
{
    /// <summary>
    /// The member's access (tenant, role, permissions) when the user is a member and the tenant has access; <see cref="TenantAccessErrors.Required"/> when none is named,
    /// <see cref="TenantAccessErrors.NotAllowed"/> for a non-member (checked first, so a non-member never learns the status),
    /// then <see cref="TenantAccessErrors.Leaving"/>, <see cref="TenantAccessErrors.Suspended"/> or <see cref="TenantAccessErrors.Expired"/> (suspended wins).
    /// </summary>
    public async Task<Result<MemberAccess>> CheckAsync(
        string? userId, string? tenantId, CancellationToken cancellationToken, bool forExport = false)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            return Result.Failure<MemberAccess>(TenantAccessErrors.Required);
        }

        if (!Guid.TryParse(userId, out var user) || tenantId.Length > Tenant.IdMaxLength)
        {
            return Result.Failure<MemberAccess>(TenantAccessErrors.NotAllowed);
        }

        // One query for the membership, the tenant and the member's role: the permissions are read on every request, never from the token.
        var found = await (
            from member in db.TenantMembers
            where member.UserId == user && member.TenantId == tenantId
            join tenant in db.Tenants on member.TenantId equals tenant.Id
            join role in db.TenantRoles on new { member.TenantId, member.RoleId } equals new { role.TenantId, RoleId = role.Id }
            select new { tenant, role, member.SiteLimited, member.SiteIds }).AsNoTracking().SingleOrDefaultAsync(cancellationToken);

        if (found is null)
        {
            return Result.Failure<MemberAccess>(TenantAccessErrors.NotAllowed);
        }

        var now = DateTimeOffset.UtcNow;
        var leaving = found.tenant.Status == TenantStatus.Leaving;
        if (forExport ? !found.tenant.IsOpenForExportOn(now) : !found.tenant.IsOpenOn(now))
        {
            // Leaving first: its expiry may have passed too, and that is not the reason to name.
            return Result.Failure<MemberAccess>(found.tenant.Status switch
            {
                TenantStatus.Leaving => TenantAccessErrors.Leaving,
                TenantStatus.Suspended => TenantAccessErrors.Suspended,
                _ => TenantAccessErrors.Expired,
            });
        }

        var summary = new TenantSummary(found.tenant.Id, found.tenant.Name, found.tenant.Status, HasAccess: true);
        var permissions = SiteLimitRules.Effective(found.role.Permissions, found.SiteLimited);
        // Of what `me` lists, so also not cut down for a leaving company: the app compares the two.
        var version = AccessVersion.Of(found.tenant.Id, permissions, found.SiteLimited, found.SiteIds);
        if (leaving)
        {
            // The one permission that still means something is the export (AC-60.6).
            permissions.IntersectWith([PermissionKey.CompanyDataExport]);
        }

        return Result.Success(new MemberAccess(summary, permissions, found.SiteLimited, found.SiteIds, version));
    }

    /// <summary>
    /// Success when the tenant of a portal link has access, and also for a tenant that does not exist (an unknown link goes
    /// on to its 404); <see cref="TenantAccessErrors.Unavailable"/> otherwise.
    /// </summary>
    public async Task<Result> CheckPortalLinkAsync(string tenantId, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(row => row.Id == tenantId, cancellationToken);
        return tenant is null || tenant.IsOpenOn(DateTimeOffset.UtcNow) ? Result.Success() : Result.Failure(TenantAccessErrors.Unavailable);
    }
}
