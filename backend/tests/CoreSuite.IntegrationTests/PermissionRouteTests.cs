using System.Text.Json;
using CoreSuite.Api.Tenancy;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 31: every admin endpoint names what it needs (AC-31.5), and the middleware refuses one that names nothing.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PermissionRouteTests(ApiFactory factory)
{
    private sealed class FixedUser(string userId) : ICurrentUser
    {
        public string? UserId { get; } = userId;

        public string? Email => null;
    }

    private IEnumerable<RouteEndpoint> AdminEndpoints() =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("api/admin/", StringComparison.OrdinalIgnoreCase));

    [Fact]
    [Trait("AC", "AC-31.5")]
    public void Every_admin_route_names_a_permission_or_any_member_and_only_me_is_exempt()
    {
        var unnamed = new List<string>();
        var both = new List<string>();
        var exempt = new List<string>();
        foreach (var endpoint in AdminEndpoints())
        {
            var named = endpoint.Metadata.GetMetadata<AnyMemberAttribute>() is not null
                || endpoint.Metadata.GetOrderedMetadata<RequirePermissionAttribute>().Count > 0;
            if (endpoint.Metadata.GetMetadata<AnyMemberAttribute>() is not null && endpoint.Metadata.GetOrderedMetadata<RequirePermissionAttribute>().Count > 0)
            {
                both.Add(endpoint.RoutePattern.RawText!);
            }

            if (endpoint.Metadata.GetMetadata<TenantAccessAttribute>()?.Mode == TenantAccessMode.None)
            {
                exempt.Add(endpoint.RoutePattern.RawText!);
            }
            else if (!named)
            {
                unnamed.AddRange(endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Select(method => $"{method} {endpoint.RoutePattern.RawText}"));
            }
        }

        Assert.Empty(unnamed);
        Assert.Empty(both);
        Assert.Equal(["api/admin/me"], exempt.Select(route => route.ToLowerInvariant()));
        Assert.True(AdminEndpoints().Count() > 50, "The route listing found too few endpoints to be the whole API.");
    }

    [Fact]
    [Trait("AC", "AC-31.5")]
    public void The_hand_written_table_of_the_matrix_names_exactly_the_admin_routes_there_are()
    {
        var routes = AdminEndpoints()
            .Where(endpoint => endpoint.Metadata.GetMetadata<TenantAccessAttribute>()?.Mode != TenantAccessMode.None)
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Select(method => $"{method} {endpoint.RoutePattern.RawText}"))
            .Select(route => route.ToLowerInvariant()).Order().ToList();

        Assert.Equal([.. PermissionExpectations.Routes.Keys.Select(route => route.ToLowerInvariant()).Order()], routes);
    }

    [Fact]
    [Trait("AC", "AC-31.5")]
    public void Every_admin_route_needs_exactly_the_permissions_the_hand_written_table_gives_it_and_an_empty_row_means_any_member()
    {
        var wrong = new List<string>();
        foreach (var endpoint in AdminEndpoints().Where(endpoint => endpoint.Metadata.GetMetadata<TenantAccessAttribute>()?.Mode != TenantAccessMode.None))
        {
            var actual = endpoint.Metadata.GetOrderedMetadata<RequirePermissionAttribute>()
                .Select(attribute => JsonSerializer.Serialize(attribute.Permission).Trim('"')).ToHashSet();
            if (actual.Count == 0 && endpoint.Metadata.GetMetadata<AnyMemberAttribute>() is not null)
            {
                actual.Add("[AnyMember]");
            }

            foreach (var method in endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods)
            {
                var route = $"{method} {endpoint.RoutePattern.RawText}";
                var row = PermissionExpectations.Routes.TryGetValue(route, out var names) ? names : null;
                var expected = row is null ? null : (row.Length == 0 ? ["[AnyMember]"] : row).ToHashSet();
                if (expected is null || !expected.SetEquals(actual))
                {
                    wrong.Add($"{route}: expected [{string.Join(", ", expected ?? [])}] but the route has [{string.Join(", ", actual)}]");
                }
            }
        }

        Assert.Empty(wrong);
    }

    private async Task<(bool Reached, int Status, string? Reason)> RunAsync(KitUser user, string tenantId, params object[] metadata)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = new MemoryStream();
        context.Request.Headers[TenantAccessAttribute.HeaderName] = tenantId;
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection([new TenantAccessAttribute(TenantAccessMode.Member), .. metadata]), "probe"));
        var reached = false;
        var middleware = new TenantMiddleware(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(
            context,
            scope.ServiceProvider.GetRequiredService<TenantAccessGuard>(),
            new FixedUser(user.Id.ToString()),
            scope.ServiceProvider.GetRequiredService<CurrentMember>(),
            scope.ServiceProvider.GetRequiredService<PortalLinkTenants>());

        context.Response.Body.Position = 0;
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync();
        var reason = text.Length == 0 ? null : System.Text.Json.JsonDocument.Parse(text).RootElement.GetProperty("reason").GetString();
        return (reached, context.Response.StatusCode, reason);
    }

    [Fact]
    [Trait("AC", "AC-31.5")]
    [Trait("AC", "AC-31.4")]
    public async Task A_member_endpoint_that_names_nothing_is_refused_even_for_an_owner_and_every_named_permission_is_needed()
    {
        var tenant = await factory.CreateTenantAsync();
        var owner = await factory.CreateMemberAsync(tenant, SystemRole.Owner);
        var admin = await factory.CreateMemberAsync(tenant, SystemRole.Admin);

        var neither = await RunAsync(owner, tenant);
        Assert.Equal((false, StatusCodes.Status403Forbidden, "permission_denied"), neither);

        // Admin holds candidates.read but not roles.manage: both are needed.
        var both = new object[] { new RequirePermissionAttribute(PermissionKey.CandidatesRead), new RequirePermissionAttribute(PermissionKey.RolesManage) };
        Assert.Equal((false, StatusCodes.Status403Forbidden, "permission_denied"), await RunAsync(admin, tenant, both));
        Assert.True((await RunAsync(owner, tenant, both)).Reached);

        Assert.True((await RunAsync(admin, tenant, new AnyMemberAttribute())).Reached);

        // Both on one endpoint: the permission wins, so [AnyMember] cannot open what a permission closes.
        var bothKinds = new object[] { new AnyMemberAttribute(), new RequirePermissionAttribute(PermissionKey.RolesManage) };
        Assert.Equal((false, StatusCodes.Status403Forbidden, "permission_denied"), await RunAsync(admin, tenant, bothKinds));
        Assert.True((await RunAsync(owner, tenant, bothKinds)).Reached);
    }
}
