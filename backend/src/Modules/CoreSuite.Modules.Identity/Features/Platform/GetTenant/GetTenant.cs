using CoreSuite.Modules.Identity.Platform;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Platform.GetTenant;

/// <summary>One company with its allowed status changes and its first-Owner state.</summary>
public sealed class GetTenantHandler(IdentityDbContext db, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(string id, CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        return tenant is null
            ? Result.Failure<TenantDetail>(PlatformErrors.TenantNotFound)
            : Result.Success(await db.ToDetailAsync(tenant, directory, time.GetUtcNow(), ct));
    }
}
