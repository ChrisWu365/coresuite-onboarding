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
    /// The tenant when the user is a member and it has access; <see cref="TenantAccessErrors.Required"/> when none is named,
    /// <see cref="TenantAccessErrors.NotAllowed"/> for a non-member (checked first, so a non-member never learns the status),
    /// then <see cref="TenantAccessErrors.Suspended"/> or <see cref="TenantAccessErrors.Expired"/> (suspended wins).
    /// </summary>
    public async Task<Result<TenantSummary>> CheckAsync(string? userId, string? tenantId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            return Result.Failure<TenantSummary>(TenantAccessErrors.Required);
        }

        if (!Guid.TryParse(userId, out var user) || tenantId.Length > Tenant.IdMaxLength)
        {
            return Result.Failure<TenantSummary>(TenantAccessErrors.NotAllowed);
        }

        var found = await (
            from member in db.TenantMembers
            where member.UserId == user && member.TenantId == tenantId
            join tenant in db.Tenants on member.TenantId equals tenant.Id
            select tenant).AsNoTracking().SingleOrDefaultAsync(cancellationToken);

        if (found is null)
        {
            return Result.Failure<TenantSummary>(TenantAccessErrors.NotAllowed);
        }

        var now = DateTimeOffset.UtcNow;
        if (!found.IsOpenOn(now))
        {
            return Result.Failure<TenantSummary>(found.Status == TenantStatus.Suspended ? TenantAccessErrors.Suspended : TenantAccessErrors.Expired);
        }

        return Result.Success(new TenantSummary(found.Id, found.Name, found.Status, HasAccess: true));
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
