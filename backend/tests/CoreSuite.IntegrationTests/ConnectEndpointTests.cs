using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ConnectEndpointTests(ApiFactory factory)
{
    [Fact]
    public async Task Discovery_document_advertises_the_endpoints_and_pkce()
    {
        using var client = factory.CreateClient();

        var document = await client.GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration");

        Assert.Equal("http://localhost/connect/authorize", document.GetProperty("authorization_endpoint").GetString());
        Assert.Equal("http://localhost/connect/token", document.GetProperty("token_endpoint").GetString());
        Assert.Equal("http://localhost/connect/logout", document.GetProperty("end_session_endpoint").GetString());
        Assert.Contains("S256", document.GetProperty("code_challenge_methods_supported").EnumerateArray().Select(method => method.GetString()));
    }

    [Fact]
    public async Task Forwarded_proto_header_makes_the_issuer_https()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/.well-known/openid-configuration");
        request.Headers.Add("X-Forwarded-Proto", "https");

        using var response = await client.SendAsync(request);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("https://localhost/", document.GetProperty("issuer").GetString());
    }

    [Fact]
    public async Task Authorize_without_pkce_is_rejected()
    {
        using var browser = factory.CreateBrowser();
        var url = QueryHelpers.AddQueryString("/connect/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = OAuthFlow.ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = OAuthFlow.RedirectUri,
            ["scope"] = "openid",
        });

        using var response = await browser.GetAsync(url);

        // Rejected outright: no login page, no authorization code.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("code_challenge", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Logout_clears_the_login_cookie_and_returns_to_the_spa()
    {
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);
        var postLogoutUri = ApiFactory.SpaOrigin + "/";

        using var response = await browser.GetAsync(QueryHelpers.AddQueryString("/connect/logout", new Dictionary<string, string?>
        {
            ["id_token_hint"] = tokens.IdToken,
            ["post_logout_redirect_uri"] = postLogoutUri,
        }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(postLogoutUri, response.Headers.Location!.AbsoluteUri);

        // With the cookie gone, a new authorization request must go through the login page again.
        using var authorize = await browser.GetAsync(QueryHelpers.AddQueryString("/connect/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = OAuthFlow.ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = OAuthFlow.RedirectUri,
            ["scope"] = "openid",
            ["code_challenge"] = new string('a', 43),
            ["code_challenge_method"] = "S256",
        }));
        Assert.Equal("/account/login", authorize.Headers.Location!.AbsolutePath);
    }
}
