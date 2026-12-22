using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;

namespace CoreSuite.IntegrationTests;

public sealed record TokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken,
    [property: JsonPropertyName("id_token")] string? IdToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn);

/// <summary>Drives the Authorization Code + PKCE flow the way a browser and the SPA would.</summary>
public static partial class OAuthFlow
{
    public const string ClientId = "coresuite-spa";

    public const string RedirectUri = ApiFactory.SpaOrigin + "/auth/callback";

    /// <summary>What the SPA asks for today; before slice 31 it also asked for <c>roles</c>.</summary>
    public const string Scope = "openid profile offline_access";

    public static HttpClient CreateBrowser(this WebApplicationFactory<Program> factory)
    {
        var browser = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        TwoFactorKit.Remember(browser, factory);
        return browser;
    }

    /// <summary>
    /// Signs the given user in through the full flow and returns a client that sends the bearer token and, like the
    /// SPA, the tenant it works in (the default tenant unless told otherwise; <c>null</c> sends no tenant).
    /// </summary>
    public static async Task<HttpClient> CreateApiClientAsync(
        this ApiFactory factory, string email, string password, string? tenantId = DefaultTenant.Id)
    {
        using var browser = factory.CreateBrowser();
        var tokens = await SignInAsync(browser, email, password);

        var client = factory.CreateDefaultClient(new RenewingBearerHandler(async () =>
        {
            using var again = factory.CreateBrowser();
            return await SignInAsync(again, email, password);
        }, tokens));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        if (tenantId is not null)
        {
            client.DefaultRequestHeaders.Add(TenantAccessAttribute.HeaderName, tenantId);
        }

        // Every invite needs an active contract template (slice 13); the shared database may hold none yet.
        if (tenantId is not null && string.Equals(email, ApiFactory.AdminEmail, StringComparison.OrdinalIgnoreCase))
        {
            await ContractTemplateKit.EnsureActiveTemplateAsync(client);
        }

        return client;
    }

    /// <summary>Posts the login form (with its antiforgery token) and returns the server's response.</summary>
    public static async Task<HttpResponseMessage> PostLoginAsync(HttpClient browser, Uri loginUrl, string email, string password)
    {
        var html = await browser.GetStringAsync(loginUrl);
        var antiforgeryToken = AntiforgeryField().Match(html).Groups[1].Value;
        Assert.NotEmpty(antiforgeryToken);

        return await browser.PostAsync(loginUrl, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["__RequestVerificationToken"] = antiforgeryToken,
        }));
    }

    public static async Task<TokenResponse> SignInAsync(HttpClient browser, string email, string password, string scope = Scope)
    {
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var authorizeUrl = QueryHelpers.AddQueryString("/connect/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = RedirectUri,
            ["scope"] = scope,
            ["state"] = "test-state",
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
        });

        // 1. Not signed in yet: the authorize endpoint sends the browser to the login page.
        using var toLogin = await browser.GetAsync(authorizeUrl);
        Assert.Equal(HttpStatusCode.Redirect, toLogin.StatusCode);
        var loginUrl = toLogin.Headers.Location!;
        Assert.Equal("/account/login", loginUrl.AbsolutePath);

        // 2. Submitting valid credentials returns the browser to the authorize endpoint.
        using var loggedIn = await TwoFactorKit.LoginAsync(browser, loginUrl, email, password);
        Assert.Equal(HttpStatusCode.Redirect, loggedIn.StatusCode);

        // 3. Now authenticated by the Identity cookie: an authorization code is sent to the SPA callback.
        using var toCallback = await browser.GetAsync(loggedIn.Headers.Location);
        Assert.Equal(HttpStatusCode.Redirect, toCallback.StatusCode);
        var callback = toCallback.Headers.Location!;
        Assert.StartsWith(RedirectUri, callback.AbsoluteUri);
        var query = QueryHelpers.ParseQuery(callback.Query);
        Assert.Equal("test-state", query["state"]);

        // 4. The code is exchanged together with the PKCE verifier.
        return await RequestTokenAsync(browser, new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = ClientId,
            ["code"] = query["code"].ToString(),
            ["redirect_uri"] = RedirectUri,
            ["code_verifier"] = verifier,
        });
    }

    public static async Task<TokenResponse> RequestTokenAsync(HttpClient client, Dictionary<string, string> form)
    {
        using var response = await client.PostAsync("/connect/token", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();
}
