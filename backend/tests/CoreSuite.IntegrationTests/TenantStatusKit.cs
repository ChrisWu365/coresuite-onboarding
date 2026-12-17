using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Changes a tenant's status and expiry through the entity and its machine, as the code under test would (never by SQL).</summary>
internal static class TenantStatusKit
{
    public static async Task ChangeTenantAsync(this ApiFactory factory, string tenantId, Action<Tenant> change)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var tenant = await db.Tenants.SingleAsync(row => row.Id == tenantId);
        change(tenant);
        await db.SaveChangesAsync();
    }

    public static Task SuspendAsync(this ApiFactory factory, string tenantId) => factory.ChangeTenantAsync(tenantId, tenant => tenant.Suspend());

    public static Task ActivateAsync(this ApiFactory factory, string tenantId) => factory.ChangeTenantAsync(tenantId, tenant => tenant.Activate());

    public static Task ExpireAsync(this ApiFactory factory, string tenantId) =>
        factory.ChangeTenantAsync(tenantId, tenant => tenant.SetExpiry(DateTimeOffset.UtcNow.AddSeconds(-1)));

    public static Task ClearExpiryAsync(this ApiFactory factory, string tenantId) => factory.ChangeTenantAsync(tenantId, tenant => tenant.SetExpiry(null));

    public static async Task<Tenant> TenantAsync(this ApiFactory factory, string tenantId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Tenants.AsNoTracking().SingleAsync(row => row.Id == tenantId);
    }
}
