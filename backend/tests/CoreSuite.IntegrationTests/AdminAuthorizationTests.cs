using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class AdminAuthorizationTests(ApiFactory factory)
{
    private const string MeUrl = "/api/admin/me";

    private sealed record MeTenant(string Id, string Name, string Role, bool IsOwner, string[] Permissions);

    private sealed record Me(string UserId, string Email, MeTenant[] Tenants);

    [Fact]
    public async Task Unauthenticated_request_returns_401()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(MeUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_bearer_token_returns_401()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");

        using var response = await client.GetAsync(MeUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_cookie_alone_does_not_authorize_the_api()
    {
        using var browser = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);

        // The browser still holds the Identity cookie, but sends no bearer token.
        using var response = await browser.GetAsync(MeUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-31.9")]
    [Trait("AC", "AC-31.16")]
    public async Task Any_signed_in_user_gets_200_from_me_with_no_tenants_when_they_belong_to_none()
    {
        var email = $"staff-{Guid.NewGuid():N}@coresuite.test";
        var password = $"Aa1!{Guid.NewGuid():N}";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var created = await users.CreateAsync(new IdentityUser<Guid> { UserName = email, Email = email }, password);
            Assert.True(created.Succeeded);
        }

        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, email, password);

        using var response = await GetMeAsync(tokens.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.Content.ReadFromJsonAsync<Me>())!.Tenants);
    }

    [Fact]
    public async Task Admin_signs_in_with_pkce_and_reads_own_profile()
    {
        using var browser = factory.CreateBrowser();

        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);

        // 15 minutes (AC-01.36), minus the moment that passed while the response was produced.
        Assert.InRange(tokens.ExpiresIn, 890, 900);
        Assert.False(string.IsNullOrEmpty(tokens.IdToken));
        Assert.False(string.IsNullOrEmpty(tokens.RefreshToken));

        using var response = await GetMeAsync(tokens.AccessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<Me>();
        Assert.NotNull(me);
        Assert.True(Guid.TryParse(me.UserId, out var userId) && userId != Guid.Empty);
        Assert.Equal(ApiFactory.AdminEmail, me.Email);
        // The seeded administrator is the Owner of the default tenant; the role is read from the membership in the database on every request.
        var tenant = Assert.Single(me.Tenants);
        Assert.Equal(DefaultTenant.Id, tenant.Id);
        Assert.Equal("Owner", tenant.Role);
        Assert.True(tenant.IsOwner);
        Assert.Contains("roles.manage", tenant.Permissions);
    }

    [Fact]
    public async Task Refresh_token_yields_a_new_working_access_token()
    {
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);

        using var client = factory.CreateClient();
        var refreshed = await OAuthFlow.RequestTokenAsync(client, new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = OAuthFlow.ClientId,
            ["refresh_token"] = tokens.RefreshToken!,
        });

        Assert.NotEqual(tokens.AccessToken, refreshed.AccessToken);
        using var response = await GetMeAsync(refreshed.AccessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_redisplays_the_login_page_without_signing_in()
    {
        using var browser = factory.CreateBrowser();
        var loginUrl = new Uri("/account/login?ReturnUrl=%2F", UriKind.Relative);

        using var response = await OAuthFlow.PostLoginAsync(browser, loginUrl, ApiFactory.AdminEmail, "wrong-password");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid email or password.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_never_redirects_to_another_site()
    {
        // The password step and the code step both honour only a local return address.
        var (email, _) = await AccountKit.CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        var loginUrl = new Uri("/account/login?ReturnUrl=https%3A%2F%2Fevil.example", UriKind.Relative);

        using var password = await OAuthFlow.PostLoginAsync(browser, loginUrl, email, AccountSecurityTests.Password);
        Assert.Equal(HttpStatusCode.Redirect, password.StatusCode);
        Assert.DoesNotContain("evil.example", password.Headers.Location!.OriginalString);

        var twoFactor = new Uri("/account/two-factor?ReturnUrl=https%3A%2F%2Fevil.example", UriKind.Relative);
        using var response = await TwoFactorKit.PostCodeAsync(browser, twoFactor, await TwoFactorKit.NextCodeAsync(factory, email));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Login_form_without_antiforgery_token_is_rejected()
    {
        using var browser = factory.CreateBrowser();

        using var response = await browser.PostAsync("/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = ApiFactory.AdminEmail,
            ["Password"] = factory.AdminPassword,
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<HttpResponseMessage> GetMeAsync(string accessToken)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, MeUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await client.SendAsync(request);
    }
}
