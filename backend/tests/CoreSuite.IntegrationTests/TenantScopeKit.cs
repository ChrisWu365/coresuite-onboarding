using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The business tables belong to a tenant and a database context binds to one when it is created, so a test that opens a
/// context itself says which tenant it works in (the default tenant unless it names another).
/// </summary>
internal static class TenantScopeKit
{
    private static readonly AsyncLocal<string?> Ambient = new();

    /// <summary>
    /// Until disposed, the test kits that open a context themselves (<c>QueryAsync</c> and the like) work in this tenant, so
    /// the flows of the kits can be run for a second tenant unchanged.
    /// </summary>
    public static IDisposable Working(string tenantId)
    {
        var before = Ambient.Value;
        Ambient.Value = tenantId;
        return new Restore(before);
    }

    private sealed class Restore(string? before) : IDisposable
    {
        public void Dispose() => Ambient.Value = before;
    }

    /// <summary>The scope's <see cref="HrDbContext"/>, bound to <paramref name="tenantId"/> (else the tenant being worked in, else the default); it is disposed with the scope.</summary>
    public static HrDbContext TenantDb(this IServiceScope scope, string? tenantId = null)
    {
        var id = tenantId ?? Ambient.Value ?? DefaultTenant.Id;
        scope.ServiceProvider.GetRequiredService<IMultiTenantContextSetter>().MultiTenantContext =
            new MultiTenantContext<TenantInfo>(HrTenant.Of(id, SiteScope.Everyone));
        return scope.ServiceProvider.GetRequiredService<HrDbContext>();
    }

    /// <summary>
    /// Like <see cref="TenantDb"/>, but on the owner's connection: for the few tests that need what the application's role may not do
    /// (<c>SET session_replication_role</c> to write behind the handler's back) or must see rows of every tenant. Never for the thing under test.
    /// </summary>
    public static HrDbContext OwnerTenantDb(this IServiceScope scope, string? tenantId = null)
    {
        var db = scope.TenantDb(tenantId);
        db.Database.SetConnectionString(scope.ServiceProvider.GetRequiredService<IConfiguration>()["ConnectionStrings:Owner"]);
        return db;
    }
}

/// <summary>A tenant directory with a fixed list, for a test host that wires only the HR module.</summary>
internal sealed class FixedTenantDirectory(params string[] ids) : ITenantDirectory
{
    public Task<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>(ids);

    public Task<IReadOnlyList<string>> ListIdsWithAccessAsync(CancellationToken cancellationToken) => ListIdsAsync(cancellationToken);

    public Task<TenantMailProfile?> GetMailProfileAsync(string tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<TenantMailProfile?>(ids.Contains(tenantId) ? new TenantMailProfile(tenantId, null) : null);
}
