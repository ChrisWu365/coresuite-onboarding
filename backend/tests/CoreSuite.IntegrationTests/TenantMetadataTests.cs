using CoreSuite.Modules.Identity.Features.Me;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>An <c>api/</c> endpoint that does not say how it gets its tenant would skip the tenant check without anyone noticing.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantMetadataTests(ApiFactory factory)
{
    private IEnumerable<RouteEndpoint> ApiEndpoints() => factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
        .OfType<RouteEndpoint>()
        .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("api/", StringComparison.OrdinalIgnoreCase)
            && endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>() is not null);

    [Fact]
    [Trait("AC", "AC-29.7")]
    public void Every_api_controller_endpoint_has_the_expected_tenant_access_mode()
    {
        var endpoints = ApiEndpoints().ToList();
        Assert.NotEmpty(endpoints);

        foreach (var endpoint in endpoints)
        {
            var pattern = endpoint.RoutePattern.RawText!;
            var mode = endpoint.Metadata.GetMetadata<TenantAccessAttribute>()?.Mode;
            var expected = string.Equals(pattern, "api/admin/me", StringComparison.OrdinalIgnoreCase) ? TenantAccessMode.None
                : pattern.StartsWith("api/admin/", StringComparison.OrdinalIgnoreCase) ? TenantAccessMode.Member
                : pattern.StartsWith("api/platform/", StringComparison.OrdinalIgnoreCase) ? TenantAccessMode.Platform
                : pattern.StartsWith("api/public/", StringComparison.OrdinalIgnoreCase) ? TenantAccessMode.PortalLink
                : string.Equals(pattern, "api/data-exports/{id:guid}/file", StringComparison.Ordinal) ? TenantAccessMode.ExportTicket
                : (TenantAccessMode?)null;
            Assert.True(expected is not null, $"{pattern} is under api/ but is neither an admin, a platform nor a public route.");
            Assert.True(mode == expected, $"{endpoint.DisplayName}: expected {expected}, found {mode?.ToString() ?? "no metadata"}.");
        }
    }

    [Fact]
    [Trait("AC", "AC-29.9")]
    public void The_me_endpoint_is_the_only_admin_endpoint_without_a_tenant()
    {
        var none = ApiEndpoints()
            .Where(endpoint => endpoint.Metadata.GetMetadata<TenantAccessAttribute>()?.Mode == TenantAccessMode.None)
            .ToList();

        var only = Assert.Single(none);
        Assert.Equal("api/admin/me", only.RoutePattern.RawText, ignoreCase: true);
        Assert.Equal(typeof(MeController).FullName, only.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()!.ControllerTypeInfo.FullName);
    }
}
