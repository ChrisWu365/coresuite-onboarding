using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>A tenant as shown to its member: id and name.</summary>
/// <param name="Id">The tenant id, sent back in the <c>X-Tenant-Id</c> header.</param>
/// <param name="Name">The company name.</param>
public sealed record TenantSummary(string Id, string Name);

/// <summary>
/// The one place that decides whether a signed-in user may work in a tenant: a single query on membership and
/// tenant, read from the database on every request. Slice 37 adds the status check here.
/// </summary>
public sealed class TenantAccessGuard(IdentityDbContext db)
{
    /// <summary>The tenant when the user is a member; <see cref="TenantAccessErrors.Required"/> when none is named, otherwise <see cref="TenantAccessErrors.NotAllowed"/>.</summary>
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
            select new TenantSummary(tenant.Id, tenant.Name)).SingleOrDefaultAsync(cancellationToken);

        return found is null
            ? Result.Failure<TenantSummary>(TenantAccessErrors.NotAllowed)
            : Result.Success(found);
    }
}
