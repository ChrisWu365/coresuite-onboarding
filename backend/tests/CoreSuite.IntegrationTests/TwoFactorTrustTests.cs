using System.Net;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The trusted browser, a password reset that keeps two-factor, and the rate limit of the code page (slice 32).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TwoFactorTrustTests(ApiFactory factory)
{
    private static readonly Uri LoginWithReturn = TwoFactorSignInTests.LoginWithReturn;

    private Task<(string Email, Guid Id, IReadOnlyList<string> Codes, HttpClient Browser, Uri TwoFactor)> AtCodePageAsync() =>
        TwoFactorSignInTests.AtCodePageAsync(factory);

    [Fact]
    [Trait("AC", "AC-38.7")]
    public async Task A_trusted_browser_is_not_asked_again_for_thirty_days_and_an_untrusted_one_is()
    {
        var (email, _, _, browser, twoFactor) = await AtCodePageAsync();
        using var session = browser;
        using var trusted = await PostCodeAsync(browser, twoFactor, await NextCodeAsync(factory, email), trust: true);
        var cookie = Assert.Single(trusted.Headers.GetValues("Set-Cookie"), value => value.Contains("TwoFactorRememberMe", StringComparison.Ordinal));
        var expiresText = cookie.Split(';').Single(part => part.Trim().StartsWith("expires=", StringComparison.OrdinalIgnoreCase)).Trim()["expires=".Length..];
        var expires = DateTimeOffset.Parse(expiresText, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange((expires - DateTimeOffset.UtcNow).TotalDays, 29.9, 30.1);

        using var again = await OAuthFlow.PostLoginAsync(browser, LoginWithReturn, email, AccountSecurityTests.Password);
        Assert.Equal("/connect/authorize?x=1", again.Headers.Location!.OriginalString);

        using var other = factory.CreateBrowser();
        using var otherLogin = await OAuthFlow.PostLoginAsync(other, LoginWithReturn, email, AccountSecurityTests.Password);
        Assert.Equal(TwoFactorPath, otherLogin.Headers.Location.PathOf());
        using var notTrusted = await PostCodeAsync(other, otherLogin.Headers.Location!, await NextCodeAsync(factory, email));
        Assert.DoesNotContain(notTrusted.Headers.GetValues("Set-Cookie"), value => value.Contains("TwoFactorRememberMe", StringComparison.Ordinal));
        using var next = await OAuthFlow.PostLoginAsync(other, LoginWithReturn, email, AccountSecurityTests.Password);
        Assert.Equal(TwoFactorPath, next.Headers.Location.PathOf());
    }

    [Fact]
    [Trait("AC", "AC-38.7")]
    public async Task A_password_change_ends_the_trust_even_in_the_browser_that_made_it()
    {
        var (email, _, _, browser, twoFactor) = await AtCodePageAsync();
        using var session = browser;
        using var trusted = await PostCodeAsync(browser, twoFactor, await NextCodeAsync(factory, email), trust: true);
        using var change = await PostChangeAsync(browser, AccountSecurityTests.Password, NewPassword);
        Assert.Contains("Password changed", await change.Content.ReadAsStringAsync());

        // The change refreshed this browser's own sign-in; the trust is a separate cookie and must not survive the new stamp.
        using var again = await OAuthFlow.PostLoginAsync(browser, LoginWithReturn, email, NewPassword);

        Assert.Equal(TwoFactorPath, again.Headers.Location.PathOf());
    }

    [Fact]
    [Trait("AC", "AC-38.8")]
    public async Task A_password_reset_by_email_keeps_two_factor_and_the_next_sign_in_still_asks_for_a_code()
    {
        var (email, _, _, browser, twoFactor) = await AtCodePageAsync();
        using var session = browser;
        using var trusted = await PostCodeAsync(browser, twoFactor, await NextCodeAsync(factory, email), trust: true);
        using var asked = await PostForgotAsync(browser, email);
        var link = await WaitForResetLinkAsync(factory, email);
        using var reset = await PostResetAsync(browser, link, NewPassword);
        Assert.Contains("Password changed", await reset.Content.ReadAsStringAsync());

        using var login = await OAuthFlow.PostLoginAsync(browser, LoginWithReturn, email, NewPassword);

        Assert.Equal(TwoFactorPath, login.Headers.Location.PathOf());
        using var page = await browser.GetAsync(login.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("Enter your code", await page.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-32.10")]
    public async Task Posts_to_the_code_page_are_limited_per_address_like_sign_in_posts()
    {
        await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:SignInsPerMinute", "3"));
        using var client = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        client.UseAddress("10.30.0.1");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var allowed = await PostFormAsync(client, "/account/login", TwoFactorPath, new() { ["Code"] = "123456" });
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
        }

        using var refused = await PostFormAsync(client, "/account/login", TwoFactorPath, new() { ["Code"] = "123456" });
        using var setup = await PostFormAsync(client, "/account/login", SetupPath, new() { ["Code"] = "123456" });

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains(TooManyText, await refused.Content.ReadAsStringAsync());
        // One counter for all sign-in posts, so the set-up page cannot be used to guess around the limit.
        Assert.Equal(HttpStatusCode.TooManyRequests, setup.StatusCode);
    }
}
