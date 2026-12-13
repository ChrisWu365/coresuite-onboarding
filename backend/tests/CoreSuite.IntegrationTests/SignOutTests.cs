using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace CoreSuite.IntegrationTests;

internal static class SignOutKit
{
    public static Task<HttpResponseMessage> RefreshAsync(HttpClient client, TokenResponse tokens) =>
        client.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = OAuthFlow.ClientId,
            ["refresh_token"] = tokens.RefreshToken!,
        }));

    public static async Task AssertInvalidGrantAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("invalid_grant", body.GetProperty("error").GetString());
    }

    public static string LogoutUrl(TokenResponse? tokens) => QueryHelpers.AddQueryString("/connect/logout", new Dictionary<string, string?>
    {
        ["id_token_hint"] = tokens?.IdToken,
        ["post_logout_redirect_uri"] = ApiFactory.SpaOrigin + "/",
    });
}

[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class SignOutTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-01.36")]
    public async Task A_refresh_before_sign_out_works_and_after_it_gives_invalid_grant()
    {
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);
        // A separate client without the login cookie: the id_token_hint alone must identify the user.
        using var spa = factory.CreateClient(new() { AllowAutoRedirect = false });

        using var before = await SignOutKit.RefreshAsync(spa, tokens);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        using var logout = await spa.GetAsync(SignOutKit.LogoutUrl(tokens));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        using var after = await SignOutKit.RefreshAsync(spa, tokens);
        await SignOutKit.AssertInvalidGrantAsync(after);
    }

    [Fact]
    [Trait("AC", "AC-01.36")]
    public async Task Sign_out_by_the_login_cookie_alone_revokes_nothing()
    {
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);

        // What a cross-site link or image would do: the cookie travels, the id_token_hint cannot.
        using var logout = await browser.GetAsync("/connect/logout");
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        using var after = await SignOutKit.RefreshAsync(browser, tokens);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-01.36")]
    public async Task A_tampered_id_token_hint_revokes_nothing_and_is_not_a_server_error()
    {
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);
        using var attacker = factory.CreateClient(new() { AllowAutoRedirect = false });

        foreach (var hint in new[] { "garbage", tokens.IdToken![..^4] + "AAAA" })
        {
            var url = QueryHelpers.AddQueryString("/connect/logout", new Dictionary<string, string?> { ["id_token_hint"] = hint });
            using var logout = await attacker.GetAsync(url);
            Assert.True((int)logout.StatusCode < 500, $"Unexpected {(int)logout.StatusCode} for an invalid hint.");
        }

        using var after = await SignOutKit.RefreshAsync(attacker, tokens);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-01.36")]
    public async Task Sign_out_with_nobody_signed_in_still_succeeds()
    {
        using var anonymous = factory.CreateClient(new() { AllowAutoRedirect = false });

        using var logout = await anonymous.GetAsync("/connect/logout");

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-01.36")]
    public async Task Access_tokens_live_15_minutes()
    {
        using var browser = factory.CreateBrowser();

        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);

        Assert.InRange(tokens.ExpiresIn, 890, 900);
    }
}
