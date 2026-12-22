using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 29: an admin request names its tenant in a header and is checked against the membership on every request.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantAccessTests(ApiFactory factory)
{
    private const string AdminUrl = "/api/admin/sites";

    private const string MeUrl = "/api/admin/me";

    private sealed record Tenant(string Id, string Name);

    private sealed record Me(string UserId, string Email, Tenant[] Tenants);

    [Fact]
    [Trait("AC", "AC-29.7")]
    public async Task A_member_who_names_their_tenant_is_served_as_before()
    {
        var tenant = await factory.CreateTenantAsync();
        var user = await factory.CreateAdminAsync(tenant);
        using var client = await factory.SignInAsync(user, tenant);

        using var response = await client.GetAsync(AdminUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-29.7")]
    public async Task The_default_tenant_header_works_for_the_first_administrator()
    {
        using var client = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

        using var response = await client.GetAsync(AdminUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-29.8")]
    [Trait("AC", "AC-29.42")]
    public async Task No_tenant_named_returns_403_tenant_required_and_nothing_is_guessed()
    {
        // The user belongs to exactly one tenant, and the server still does not pick it.
        var tenant = await factory.CreateTenantAsync();
        var user = await factory.CreateAdminAsync(tenant);
        using var client = await factory.SignInAsync(user, tenantId: null);

        using var none = await client.GetAsync(AdminUrl);
        using var blank = await TenantKit.GetAsync(client, AdminUrl, " ");

        Assert.Equal("tenant_required", await ProblemTestKit.ReasonAsync(none));
        Assert.Equal("tenant_required", await ProblemTestKit.ReasonAsync(blank));
    }

    [Fact]
    [Trait("AC", "AC-29.8")]
    public async Task An_unknown_tenant_and_a_tenant_the_user_does_not_belong_to_are_answered_identically()
    {
        var mine = await factory.CreateTenantAsync();
        var other = await factory.CreateTenantAsync();
        // The other tenant has a member (someone else): belonging to a tenant is not the same as the tenant having members.
        await factory.CreateAdminAsync(other);
        var user = await factory.CreateAdminAsync(mine);
        using var client = await factory.SignInAsync(user, tenantId: null);

        using var notMember = await TenantKit.GetAsync(client, AdminUrl, other);
        using var unknown = await TenantKit.GetAsync(client, AdminUrl, Guid.NewGuid().ToString());
        using var garbage = await TenantKit.GetAsync(client, AdminUrl, new string('x', 500));

        var notMemberBody = await ProblemTestKit.ReadAsync(notMember);
        var unknownBody = await ProblemTestKit.ReadAsync(unknown);
        Assert.Equal("tenant_forbidden", notMemberBody.Reason);
        Assert.Equal(notMemberBody.Reason, unknownBody.Reason);
        Assert.Equal(notMemberBody.Detail, unknownBody.Detail);
        Assert.Equal(HttpStatusCode.Forbidden, garbage.StatusCode);
        Assert.Equal("tenant_forbidden", await ProblemTestKit.ReasonAsync(garbage));
    }

    [Fact]
    [Trait("AC", "AC-29.8")]
    public async Task More_than_one_tenant_header_is_refused_as_tenant_forbidden()
    {
        var mine = await factory.CreateTenantAsync();
        var user = await factory.CreateAdminAsync(mine);
        using var client = await factory.SignInAsync(user, tenantId: null);

        using var twoLines = await TenantKit.GetAsync(client, AdminUrl, mine, mine);
        using var oneLine = await TenantKit.GetAsync(client, AdminUrl, $"{mine},{mine}");

        Assert.Equal("tenant_forbidden", await ProblemTestKit.ReasonAsync(twoLines));
        Assert.Equal("tenant_forbidden", await ProblemTestKit.ReasonAsync(oneLine));
    }

    [Fact]
    [Trait("AC", "AC-29.8")]
    public async Task The_refusal_is_a_problem_response_with_the_headers_of_every_admin_response()
    {
        using var client = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword, tenantId: null);

        using var response = await client.GetAsync(AdminUrl);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;
        Assert.Equal(403, root.GetProperty("status").GetInt32());
        Assert.Equal("Forbidden", root.GetProperty("title").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("detail").GetString()));
        Assert.StartsWith("https://", root.GetProperty("type").GetString(), StringComparison.Ordinal);
        Assert.True(root.TryGetProperty("traceId", out _));
    }

    [Fact]
    [Trait("AC", "AC-29.8")]
    [Trait("AC", "AC-31.9")]
    public async Task A_signed_in_user_without_a_membership_is_refused_by_the_tenant_check_whatever_roles_the_account_has()
    {
        // The membership decides, so this is the tenant's 403 (the global Admin role itself is covered by the next tests).
        var user = await factory.CreateUserAsync();
        using var client = await factory.SignInAsync(user, DefaultTenant.Id);

        using var response = await client.GetAsync(AdminUrl);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("tenant_forbidden", await ProblemTestKit.ReasonOrNullAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-31.9")]
    public async Task The_global_Admin_role_opens_nothing_neither_without_a_membership_nor_as_a_plain_member()
    {
        var withoutMembership = await factory.CreateGlobalAdminAsync();
        using (var client = await factory.SignInAsync(withoutMembership, DefaultTenant.Id))
        {
            using var response = await client.GetAsync(AdminUrl);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("tenant_forbidden", await ProblemTestKit.ReasonOrNullAsync(response));
        }

        var tenant = await factory.CreateTenantAsync();
        var member = await factory.CreateGlobalAdminAsync();
        await factory.AddMemberAsync(tenant, member.Id, SystemRole.Member);
        using (var client = await factory.SignInAsync(member, tenant))
        {
            using var write = await TenantKit.SendAsync(client, HttpMethod.Post, AdminUrl, tenant, new { name = "Depot" });

            Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
            Assert.Equal("permission_denied", await ProblemTestKit.ReasonOrNullAsync(write));
        }
    }

    [Fact]
    [Trait("AC", "AC-31.9")]
    public async Task The_access_token_of_a_user_who_holds_a_global_role_carries_no_role_claim()
    {
        var user = await factory.CreateGlobalAdminAsync();
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, user.Email, user.Password);

        // The access token is encrypted, so it is read the way the API reads it.
        var validation = factory.Services.GetRequiredService<OpenIddict.Validation.OpenIddictValidationService>();
        var principal = await validation.ValidateAccessTokenAsync(tokens.AccessToken);

        Assert.Equal(user.Id.ToString(), principal.FindFirst("sub")?.Value);
        Assert.Empty(principal.FindAll("role"));
        Assert.Empty(principal.FindAll(System.Security.Claims.ClaimTypes.Role));
    }

    [Fact]
    [Trait("AC", "AC-31.9")]
    public async Task A_session_from_before_slice_31_that_still_asks_for_the_roles_scope_signs_in_and_refreshes_without_a_role_claim()
    {
        const string oldScope = "openid profile roles offline_access";
        var tenant = await factory.CreateTenantAsync();
        var user = await factory.CreateGlobalAdminAsync();
        await factory.AddMemberAsync(tenant, user.Id, SystemRole.Member);
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, user.Email, user.Password, oldScope);

        // oidc-client-ts sends the stored scope list with every refresh.
        using var client = factory.CreateClient();
        var refreshed = await OAuthFlow.RequestTokenAsync(client, new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = OAuthFlow.ClientId,
            ["refresh_token"] = tokens.RefreshToken!,
            ["scope"] = oldScope,
        });

        var validation = factory.Services.GetRequiredService<OpenIddict.Validation.OpenIddictValidationService>();
        var principal = await validation.ValidateAccessTokenAsync(refreshed.AccessToken);
        Assert.Empty(principal.FindAll("role"));
        Assert.Empty(principal.FindAll(System.Security.Claims.ClaimTypes.Role));

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", refreshed.AccessToken);
        using var read = await TenantKit.SendAsync(client, HttpMethod.Get, AdminUrl, tenant);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        using var write = await TenantKit.SendAsync(client, HttpMethod.Post, AdminUrl, tenant, new { name = "Depot" });
        Assert.Equal("permission_denied", await ProblemTestKit.ReasonOrNullAsync(write));
    }

    [Fact]
    [Trait("AC", "AC-29.9")]
    public async Task Me_works_without_a_tenant_and_lists_only_the_users_tenants_sorted_by_name()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (zetaName, alphaName) = ($"Zeta Ltd {suffix}", $"Alpha Ltd {suffix}");
        var zeta = await factory.CreateTenantAsync(zetaName);
        var alpha = await factory.CreateTenantAsync(alphaName);
        var notMine = await factory.CreateTenantAsync($"Hidden Ltd {suffix}");
        var user = await factory.CreateAdminAsync(zeta, alpha);
        using var client = await factory.SignInAsync(user, tenantId: null);

        using var response = await client.GetAsync(MeUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<Me>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal([alphaName, zetaName], me!.Tenants.Select(tenant => tenant.Name));
        Assert.Equal([alpha, zeta], me.Tenants.Select(tenant => tenant.Id));
        Assert.DoesNotContain(me.Tenants, tenant => tenant.Id == notMine);
    }

    [Fact]
    [Trait("AC", "AC-29.9")]
    public async Task Me_ignores_a_tenant_header_it_is_given()
    {
        var user = await factory.CreateAdminAsync();
        using var client = await factory.SignInAsync(user, Guid.NewGuid().ToString());

        using var response = await client.GetAsync(MeUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<Me>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Empty(me!.Tenants);
    }

    [Fact]
    [Trait("AC", "AC-29.10")]
    public async Task A_removed_member_is_refused_on_the_next_request_with_the_same_access_token()
    {
        var tenant = await factory.CreateTenantAsync();
        var user = await factory.CreateAdminAsync(tenant);
        await factory.CreateAdminAsync(tenant);
        using var client = await factory.SignInAsync(user, tenant);
        using (var before = await client.GetAsync(AdminUrl))
        {
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        }

        await factory.RemoveMemberAsync(tenant, user.Id);

        using var after = await client.GetAsync(AdminUrl);
        Assert.Equal("tenant_forbidden", await ProblemTestKit.ReasonAsync(after));
    }

    [Fact]
    [Trait("AC", "AC-29.11")]
    public async Task Not_signed_in_stays_401_whatever_tenant_is_named()
    {
        using var client = factory.CreateClient();

        using var noTenant = await client.GetAsync(AdminUrl);
        using var withTenant = await TenantKit.GetAsync(client, AdminUrl, DefaultTenant.Id);
        using var unknown = await TenantKit.GetAsync(client, AdminUrl, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Unauthorized, noTenant.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withTenant.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-29.11")]
    public async Task Health_sign_in_and_token_endpoints_need_no_tenant()
    {
        using var client = factory.CreateClient();
        using var browser = factory.CreateBrowser();

        using var health = await client.GetAsync("/api/health");
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.False(string.IsNullOrEmpty(tokens.AccessToken));
    }

    [Fact]
    [Trait("AC", "AC-29.11")]
    public async Task Public_endpoints_ignore_the_tenant_header()
    {
        using var client = factory.CreateClient();

        using var response = await TenantKit.GetAsync(client, "/api/public/candidates/not-a-real-token", Guid.NewGuid().ToString());

        // An unknown link is a 404, not a tenant refusal.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
