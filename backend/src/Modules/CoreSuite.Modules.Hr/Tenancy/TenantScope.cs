using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr.Tenancy;

/// <summary>
/// Work that is not a request (start-up, the email worker) runs in a DI scope of its own per tenant. No member is behind it, so
/// it is not limited to sites.
/// </summary>
internal static class TenantScope
{
    /// <summary>
    /// Runs <paramref name="work"/> in a new scope whose tenant is <paramref name="tenantId"/>. The tenant is set before
    /// anything is resolved from the scope, because a context binds its tenant when it is created.
    /// </summary>
    public static Task RunAsync(IServiceProvider services, string tenantId, Func<IServiceProvider, Task> work) =>
        RunAsync(services.GetRequiredService<IServiceScopeFactory>(), tenantId, work);

    /// <inheritdoc cref="RunAsync(IServiceProvider, string, Func{IServiceProvider, Task})"/>
    public static async Task RunAsync(IServiceScopeFactory scopes, string tenantId, Func<IServiceProvider, Task> work)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IMultiTenantContextSetter>().MultiTenantContext =
            new MultiTenantContext<TenantInfo>(HrTenant.Of(tenantId, SiteScope.Everyone));
        await work(scope.ServiceProvider);
    }

    /// <summary>True when the context's connections show only the people at some sites.</summary>
    public static bool IsSiteLimited(this HrDbContext db) =>
        ((IMultiTenantDbContext)db).TenantInfo is HrTenant { SiteScope.SiteIds: not null };

    /// <summary>The tenant this context is bound to, for the raw SQL that names it. Throws without one: a statement must never run unscoped.</summary>
    public static string RequiredTenantId(this HrDbContext db) =>
        ((IMultiTenantDbContext)db).TenantInfo?.Id ?? throw new InvalidOperationException("The database context has no tenant.");
}
