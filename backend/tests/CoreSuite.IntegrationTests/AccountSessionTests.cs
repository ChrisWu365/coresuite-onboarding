using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.AccountKit;

namespace CoreSuite.IntegrationTests;

/// <summary>After a password change nothing issued before it can obtain new tokens (slice 32).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class AccountSessionTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-32.15")]
    public async Task A_sign_in_cookie_from_before_a_password_change_gets_no_code_at_once()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        using var loggedIn = await TwoFactorKit.LoginAsync(browser, LoginUrl, email, AccountSecurityTests.Password);
        Assert.StartsWith(OAuthFlow.RedirectUri, (await AuthorizeLocationAsync(browser))!.AbsoluteUri);

        // Changed by someone else (a reset on another device), so this browser's cookie is the stale one.
        await WithUserAsync(factory, email, (users, user) => users.ChangePasswordAsync(user, AccountSecurityTests.Password, "Aa1!changed-elsewhere"));

        // No wait: the framework would re-check the cookie only every 30 minutes by default.
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(browser))!.AbsolutePath);
    }

    [Fact]
    [Trait("AC", "AC-32.3")]
    [Trait("AC", "AC-32.15")]
    public async Task A_refresh_token_from_before_a_password_change_gives_invalid_grant()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, email, AccountSecurityTests.Password);
        // Not through the pages, so nothing revokes the token: only the security stamp it carries can refuse it.
        await WithUserAsync(factory, email, (users, user) => users.ChangePasswordAsync(user, AccountSecurityTests.Password, "Aa1!changed-elsewhere"));

        using var refresh = await SignOutKit.RefreshAsync(browser, tokens);

        await SignOutKit.AssertInvalidGrantAsync(refresh);
    }

    [Fact]
    [Trait("AC", "AC-32.15")]
    public async Task A_refresh_without_a_password_change_still_works_and_the_identity_token_never_holds_the_stamp()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, email, AccountSecurityTests.Password);
        string stamp;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser<Guid>>>();
            stamp = (await users.FindByEmailAsync(email))!.SecurityStamp!;
        }

        using var refresh = await SignOutKit.RefreshAsync(browser, tokens);

        Assert.Equal(System.Net.HttpStatusCode.OK, refresh.StatusCode);
        var payload = Encoding.UTF8.GetString(Base64Url(tokens.IdToken!.Split('.')[1]));
        Assert.DoesNotContain(stamp, payload);
        Assert.DoesNotContain("stamp", payload, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(email, JsonDocument.Parse(payload).RootElement.GetProperty("email").GetString());
    }

    private static byte[] Base64Url(string value) =>
        Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlDecode(value);
}
