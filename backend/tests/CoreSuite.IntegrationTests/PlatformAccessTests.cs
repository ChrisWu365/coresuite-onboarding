using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Features.Me;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Who may use the platform area (slice 34): the right is separate from every tenant role and read on every request.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformAccessTests(ApiFactory factory)
{
    private const string Tenant = "tenant-x";

    // Written by hand from the slice, then compared with the endpoint metadata: a route added later fails until it is listed here.
    private static readonly (HttpMethod Method, string Path, object? Body)[] Routes =
    [
        (HttpMethod.Get, "", null),
        (HttpMethod.Post, "", new { name = "X", status = "Trial" }),
        (HttpMethod.Get, $"/{Tenant}", null),
        (HttpMethod.Put, $"/{Tenant}/name", new { name = "X", version = 1 }),
        (HttpMethod.Post, $"/{Tenant}/status", new { status = "Active", version = 1 }),
        (HttpMethod.Put, $"/{Tenant}/expiry", new { version = 1 }),
        (HttpMethod.Post, $"/{Tenant}/owner-invitation", new { email = "a@b.test" }),
        (HttpMethod.Post, $"/{Tenant}/owner-invitation/resend", null),
        (HttpMethod.Delete, $"/{Tenant}/owner-invitation", null),
        (HttpMethod.Get, $"/{Tenant}/members", null),
        (HttpMethod.Post, $"/{Tenant}/members/{Guid.Empty}/two-factor-reset", new { reason = "Lost phone" }),
        (HttpMethod.Put, $"/{Tenant}/reply-to", new { replyTo = "a@b.test", version = 1 }),
        (HttpMethod.Post, $"/{Tenant}/deletion", new { companyName = "X", reason = "TrialEnded", code = "123456", version = 1 }),
        (HttpMethod.Post, $"/{Tenant}/deletion/cancel", new { version = 1 }),
        (HttpMethod.Get, "/../tenant-deletions", null),
    ];

    [Fact]
    [Trait("AC", "AC-34.3")]
    public async Task Every_platform_route_refuses_an_owner_without_the_right_and_a_stranger_without_a_token()
    {
        Assert.Equal(Routes.Length, factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>().Count(endpoint => endpoint.RoutePattern.RawText!.StartsWith("api/platform/", StringComparison.OrdinalIgnoreCase)));
        var owner = await factory.CreateAdminAsync(DefaultTenant.Id);
        using var signedIn = await factory.SignInAsync(owner, DefaultTenant.Id);
        using var anonymous = factory.CreateClient();

        foreach (var (method, path, body) in Routes)
        {
            using var refused = await Send(signedIn, method, path, body);
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Equal("platform_forbidden", await ProblemTestKit.ReasonAsync(refused));
            using var unauthorized = await Send(anonymous, method, path, body);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        }

        using var me = await signedIn.GetAsync("/api/admin/me");
        Assert.False((await ReadAsync<MeResponse>(me)).IsPlatformAdmin);
    }

    private static Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path, object? body)
    {
        var request = new HttpRequestMessage(method, Url + path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request);
    }

    [Fact]
    [Trait("AC", "AC-34.4")]
    public async Task Taking_the_right_away_applies_to_the_very_next_request()
    {
        var user = await factory.CreateUserAsync();
        await factory.GrantPlatformAsync(user.Id);
        using var client = await factory.SignInAsync(user, null);
        using (var allowed = await client.GetAsync(Url))
        {
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        await factory.InDbAsync(async db => await db.PlatformAdmins.Where(row => row.UserId == user.Id).ExecuteDeleteAsync());

        using var refused = await client.GetAsync(Url);
        Assert.Equal("platform_forbidden", await ProblemTestKit.ReasonAsync(refused));
    }

    [Fact]
    [Trait("AC", "AC-34.2")]
    public async Task A_platform_administrator_who_is_no_member_gets_the_same_tenant_forbidden_as_anyone()
    {
        var other = await factory.CreateTenantAsync();
        using var admin = await factory.NewPlatformAdminAsync(null);
        var stranger = await factory.CreateUserAsync();
        using var plain = await factory.SignInAsync(stranger, null);

        using var asAdmin = await TenantKit.SendAsync(admin, HttpMethod.Get, "/api/admin/members", other);
        using var asStranger = await TenantKit.SendAsync(plain, HttpMethod.Get, "/api/admin/members", other);

        var body = await ProblemTestKit.ReadAsync(asAdmin);
        Assert.Equal("tenant_forbidden", body.Reason);
        Assert.Equal(body, await ProblemTestKit.ReadAsync(asStranger));
    }

    [Fact]
    [Trait("AC", "AC-34.25")]
    public async Task The_platform_works_for_an_administrator_with_no_company_or_only_a_closed_one()
    {
        using var nobody = await factory.NewPlatformAdminAsync(null);
        using var noCompany = await nobody.GetAsync("/api/admin/me");
        var me = await ReadAsync<MeResponse>(noCompany);
        Assert.True(me.IsPlatformAdmin);
        Assert.Empty(me.Tenants);
        using (var list = await nobody.GetAsync(Url))
        {
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        }

        var closed = await factory.CreateTenantAsync();
        using var admin = await factory.NewPlatformAdminAsync(closed);
        await factory.SuspendAsync(closed);

        using var platform = await admin.GetAsync(Url);
        using var tenantRoute = await TenantKit.SendAsync(admin, HttpMethod.Get, "/api/admin/members", closed);
        Assert.Equal(HttpStatusCode.OK, platform.StatusCode);
        Assert.Equal("tenant_suspended", await ProblemTestKit.ReasonAsync(tenantRoute));
    }

    [Fact]
    [Trait("AC", "AC-34.23")]
    public async Task A_platform_administrator_without_the_second_step_gets_no_new_token()
    {
        var user = await factory.CreateUserAsync();
        await factory.GrantPlatformAsync(user.Id);
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, user.Email, user.Password);
        await factory.InDbAsync(async db => await db.Users.Where(row => row.Id == user.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.TwoFactorEnabled, false)));

        using var refresh = await SignOutKit.RefreshAsync(browser, tokens);

        await SignOutKit.AssertInvalidGrantAsync(refresh);
    }
}
