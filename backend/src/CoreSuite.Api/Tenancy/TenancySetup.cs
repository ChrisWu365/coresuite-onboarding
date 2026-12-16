using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.Extensions;

namespace CoreSuite.Api.Tenancy;

public static class TenancySetup
{
    /// <summary>
    /// Finbuckle holds the tenant of the request. No strategy and no store: the tenant comes from the membership check
    /// in <see cref="TenantMiddleware"/>, never from a header on its own.
    /// </summary>
    public static IServiceCollection AddCoreSuiteTenancy(this IServiceCollection services)
    {
        services.AddMultiTenant<TenantInfo>();
        return services;
    }

    /// <summary>After <c>UseAuthorization</c>, so 401 and the role's 403 are answered first.</summary>
    public static IApplicationBuilder UseCoreSuiteTenancy(this IApplicationBuilder app) => app.UseMiddleware<TenantMiddleware>();
}
