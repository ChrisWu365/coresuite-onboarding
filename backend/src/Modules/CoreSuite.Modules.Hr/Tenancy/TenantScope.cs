using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr.Tenancy;

/// <summary>Work that is not a request (start-up, the email worker) runs in a DI scope of its own per tenant.</summary>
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
            new MultiTenantContext<TenantInfo>(new TenantInfo { Id = tenantId, Identifier = tenantId });
        await work(scope.ServiceProvider);
    }

    /// <summary>The tenant this context is bound to, for the raw SQL that names it. Throws without one: a statement must never run unscoped.</summary>
    public static string RequiredTenantId(this HrDbContext db) =>
        ((IMultiTenantDbContext)db).TenantInfo?.Id ?? throw new InvalidOperationException("The database context has no tenant.");
}
