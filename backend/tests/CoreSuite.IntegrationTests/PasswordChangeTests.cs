using System.Net;
using static CoreSuite.IntegrationTests.AccountKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Change password while signed in (slice 32): other sessions end, the current one continues, a wrong current password counts towards the lockout.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PasswordChangeTests(ApiFactory factory)
{
    private const string Old = AccountSecurityTests.Password;

    [Fact]
    [Trait("AC", "AC-32.6")]
    [Trait("AC", "AC-32.15")]
    [Trait("AC", "AC-32.16")]
    public async Task A_change_ends_the_other_sessions_keeps_the_current_one_and_sends_a_notice()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var current = factory.CreateBrowser();
        var currentTokens = await OAuthFlow.SignInAsync(current, email, Old);
        using var other = factory.CreateBrowser();
        var otherTokens = await OAuthFlow.SignInAsync(other, email, Old);

        using var response = await PostChangeAsync(current, Old, NewPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Password changed", await response.Content.ReadAsStringAsync());
        // The current browser's cookie was renewed with the new stamp: it still gets a code and still reaches the account page.
        Assert.StartsWith(OAuthFlow.RedirectUri, (await AuthorizeLocationAsync(current))!.AbsoluteUri);
        using var page = await current.GetAsync("/account/security");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        // Every other session ends: no code from the old cookie, no refresh from any token issued before.
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(other))!.AbsolutePath);
        foreach (var tokens in new[] { currentTokens, otherTokens })
        {
            using var refresh = await SignOutKit.RefreshAsync(current, tokens);
            await SignOutKit.AssertInvalidGrantAsync(refresh);
        }

        using var signIn = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(signIn, email, NewPassword);
        var notice = Assert.Single(await WaitForEmailsAsync(factory, email, "PasswordChanged"));
        Assert.DoesNotContain(NewPassword, notice.Body);
        Assert.DoesNotContain(Old, notice.Body);
        Assert.DoesNotContain("token=", notice.Body);
    }

    [Fact]
    [Trait("AC", "AC-32.7")]
    public async Task A_wrong_current_password_changes_nothing_and_five_of_them_lock_the_account()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var current = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(current, email, Old);

        using var first = await PostChangeAsync(current, "Wrong-Password1!", NewPassword);
        Assert.Contains("Your current password is not correct", await first.Content.ReadAsStringAsync());
        using var stillOld = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(stillOld, email, Old);

        // The sign-in above reset the count; five more wrong ones lock.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await PostChangeAsync(current, "Wrong-Password1!", NewPassword);
        }

        using var locked = factory.CreateBrowser();
        using var refused = await OAuthFlow.PostLoginAsync(locked, LoginUrl, email, Old);
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("Invalid email or password.", await refused.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-32.6")]
    public async Task The_account_pages_need_a_sign_in_and_the_security_page_links_to_the_change_page()
    {
        using var anonymous = factory.CreateBrowser();
        foreach (var path in new[] { "/account/security", "/account/change-password" })
        {
            using var refused = await anonymous.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
            Assert.Equal("/account/login", refused.Headers.Location!.AbsolutePath);
        }

        var (email, _) = await CreateUserAsync(factory);
        using var current = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(current, email, Old);
        var html = await current.GetStringAsync("/account/security");

        Assert.Contains("Account security", html);
        Assert.Contains(email, html);
        Assert.Contains("href=\"/account/change-password\"", html);
        Assert.Contains("Change password", html);
    }
}
