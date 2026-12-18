using System.Net;
using CoreSuite.Modules.Identity.Security;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Signing in with the second step: codes, recovery codes, the trusted browser and the lockout (slice 32).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TwoFactorSignInTests(ApiFactory factory)
{
    internal static readonly Uri LoginWithReturn = new("/account/login?ReturnUrl=%2Fconnect%2Fauthorize%3Fx%3D1", UriKind.Relative);

    internal static async Task<(string Email, Guid Id, IReadOnlyList<string> Codes, HttpClient Browser, Uri TwoFactor)> AtCodePageAsync(ApiFactory factory)
    {
        var (email, id, codes) = await CreateMemberAsync(factory);
        var browser = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(browser, LoginWithReturn, email, AccountSecurityTests.Password);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (email, id, codes, browser, login.Headers.Location!);
    }

    [Fact]
    [Trait("AC", "AC-38.4")]
    public async Task The_correct_password_asks_for_a_code_and_gives_no_token_before_it_is_accepted()
    {
        var (_, _, _, browser, twoFactor) = await AtCodePageAsync(factory);
        using var session = browser;

        Assert.Equal(TwoFactorPath, twoFactor.PathOf());
        Assert.Contains("ReturnUrl=", twoFactor.OriginalString);
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(browser)).PathOf());
        using var page = await browser.GetAsync(twoFactor);
        var html = await page.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("Enter your code", html);
        Assert.Contains(">Code</label>", html);
        Assert.Contains("autocomplete=\"one-time-code\"", html);
        Assert.Contains("Trust this browser for 30 days", html);
        Assert.Contains(">Verify</button>", html);
        Assert.Contains("Use a recovery code instead", html);
        AssertAccountHeaders(page);
        // Nobody who has not passed the password step reaches the code page, or can use it to sign in.
        using var stranger = factory.CreateBrowser();
        using var refused = await stranger.GetAsync(TwoFactorPath);
        Assert.Equal("/account/login", refused.Headers.Location.PathOf());
        using var post = await PostFormAsync(stranger, "/account/login", TwoFactorPath, new() { ["Code"] = "123456" });
        Assert.Equal("/account/login", post.Headers.Location.PathOf());
    }

    [Fact]
    [Trait("AC", "AC-38.4")]
    public async Task A_correct_code_signs_in_and_returns_to_the_address_asked_for()
    {
        var (email, _, _, browser, twoFactor) = await AtCodePageAsync(factory);
        using var session = browser;

        using var response = await PostCodeAsync(browser, twoFactor, await NextCodeAsync(factory, email));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/connect/authorize?x=1", response.Headers.Location!.OriginalString);
        Assert.StartsWith(OAuthFlow.RedirectUri, (await AuthorizeLocationAsync(browser))!.AbsoluteUri);
    }

    [Fact]
    [Trait("AC", "AC-38.5")]
    public async Task A_code_works_once_and_a_reused_one_gets_the_same_page_as_a_wrong_one()
    {
        var (email, _, _, first, firstPage) = await AtCodePageAsync(factory);
        using var firstBrowser = first;
        var code = await NextCodeAsync(factory, email);
        using var accepted = await PostCodeAsync(first, firstPage, code);
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);

        using var second = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(second, LoginWithReturn, email, AccountSecurityTests.Password);
        using var reused = await PostCodeAsync(second, login.Headers.Location!, code);
        var reusedHtml = await reused.Content.ReadAsStringAsync();
        using var wrong = await PostCodeAsync(second, login.Headers.Location!, WrongCode(code));
        var wrongHtml = await wrong.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, reused.StatusCode);
        Assert.Contains(WrongCodeText, reusedHtml);
        Assert.Equal(Normalized(wrongHtml), Normalized(reusedHtml));
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(second)).PathOf());
    }

    [Theory]
    [Trait("AC", "AC-38.5")]
    [InlineData(-1, true)]
    [InlineData(1, true)]
    [InlineData(-2, false)]
    [InlineData(2, false)]
    public async Task A_code_one_step_early_or_late_is_accepted_and_two_steps_off_is_not(int offset, bool accepted)
    {
        var (email, _, _, browser, twoFactor) = await AtCodePageAsync(factory);
        using var session = browser;
        var code = await CodeAtAsync(factory, email, offset);

        using var response = await PostCodeAsync(browser, twoFactor, code);

        Assert.Equal(accepted ? HttpStatusCode.Redirect : HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-38.5")]
    [Trait("AC", "AC-32.12")]
    public async Task Wrong_codes_count_towards_the_lockout_and_the_lockout_is_one_history_row()
    {
        var (email, id, _, browser, twoFactor) = await AtCodePageAsync(factory);
        using var session = browser;
        var code = await NextCodeAsync(factory, email);
        for (var attempt = 0; attempt < 7; attempt++)
        {
            using var wrong = await PostCodeAsync(browser, twoFactor, WrongCode(code));
            Assert.Contains(WrongCodeText, await wrong.Content.ReadAsStringAsync());
        }

        using var correct = await PostCodeAsync(browser, twoFactor, code);

        Assert.Equal(HttpStatusCode.OK, correct.StatusCode);
        Assert.Contains(WrongCodeText, await correct.Content.ReadAsStringAsync());
        Assert.Equal([AuditAction.AccountLocked], await AuditActionsAsync(factory, id));
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(browser)).PathOf());
    }

    [Fact]
    [Trait("AC", "AC-38.5")]
    public async Task Four_wrong_codes_do_not_lock_the_account()
    {
        var (email, id, _, browser, twoFactor) = await AtCodePageAsync(factory);
        using var session = browser;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var wrong = await PostCodeAsync(browser, twoFactor, WrongCode(await NextCodeAsync(factory, email)));
        }

        using var correct = await PostCodeAsync(browser, twoFactor, await NextCodeAsync(factory, email));

        Assert.Equal(HttpStatusCode.Redirect, correct.StatusCode);
        Assert.Empty(await AuditActionsAsync(factory, id));
    }

    [Fact]
    [Trait("AC", "AC-38.6")]
    [Trait("AC", "AC-38.11")]
    public async Task A_recovery_code_works_once_tells_how_many_are_left_and_writes_a_history_row()
    {
        var (email, id, codes, browser, twoFactor) = await AtCodePageAsync(factory);
        using var session = browser;
        var recoveryPage = new Uri($"{twoFactor.OriginalString}&UseRecovery=true", UriKind.Relative);
        var html = await browser.GetStringAsync(recoveryPage);
        Assert.Contains(">Recovery code</label>", html);
        Assert.Contains("Use my authenticator app instead", html);

        // Typed as it is shown: in two groups of four, in capitals.
        var shown = $"{codes[0][..4]}-{codes[0][4..]}".ToUpperInvariant();
        using var used = await PostRecoveryCodeAsync(browser, twoFactor, shown);

        var left = await used.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, used.StatusCode);
        Assert.Contains("You have 9 recovery codes left", left);
        Assert.Contains("href=\"/account/recovery-codes\"", left);
        Assert.Contains("Continue to CoreSuite", left);
        Assert.Equal([AuditAction.RecoveryCodeUsed], await AuditActionsAsync(factory, id));
        Assert.StartsWith(OAuthFlow.RedirectUri, (await AuthorizeLocationAsync(browser))!.AbsoluteUri);

        using var again = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(again, LoginWithReturn, email, AccountSecurityTests.Password);
        using var reused = await PostRecoveryCodeAsync(again, login.Headers.Location!, codes[0]);
        Assert.Equal(HttpStatusCode.OK, reused.StatusCode);
        Assert.Contains(WrongCodeText, await reused.Content.ReadAsStringAsync());
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(again)).PathOf());
        Assert.Single(await AuditActionsAsync(factory, id));
    }

    [Fact]
    [Trait("AC", "AC-38.5")]
    [Trait("AC", "AC-38.6")]
    public async Task Wrong_recovery_codes_count_towards_the_lockout_and_a_locked_account_refuses_a_valid_one()
    {
        var (_, id, codes, browser, twoFactor) = await AtCodePageAsync(factory);
        using var session = browser;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await PostRecoveryCodeAsync(browser, twoFactor, $"wrong{attempt}x");
            Assert.Contains(WrongCodeText, await wrong.Content.ReadAsStringAsync());
        }

        using var valid = await PostRecoveryCodeAsync(browser, twoFactor, codes[1]);

        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        Assert.Contains(WrongCodeText, await valid.Content.ReadAsStringAsync());
        Assert.Equal([AuditAction.AccountLocked], await AuditActionsAsync(factory, id));
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(browser)).PathOf());
    }
}
