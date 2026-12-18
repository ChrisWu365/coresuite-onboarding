using System.Net;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Moving two-factor sign-in to a new phone (slice 32); new recovery codes are in TwoFactorCodesTests.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TwoFactorChangeTests(ApiFactory factory)
{
    private const string Password = AccountSecurityTests.Password;

    private async Task<string?> StoredKeyAsync(string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        return await users.GetAuthenticatorKeyAsync((await users.FindByEmailAsync(email))!);
    }

    /// <summary>Confirms with the password and a fresh code, and returns the new-phone page's key and its sealed field.</summary>
    private async Task<(string Key, Dictionary<string, string> Fields)> ReachNewPhoneAsync(string email, HttpClient browser)
    {
        using var confirmed = await ConfirmAsync(browser, MovePath, Password, await NextCodeAsync(factory, email));
        var html = await confirmed.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.Contains("<svg", html);
        return (SetupKeyIn(html).Replace(" ", string.Empty, StringComparison.Ordinal), HiddenFields(html));
    }

    private static Task<HttpResponseMessage> FinishMoveAsync(HttpClient browser, Dictionary<string, string> fields, string code)
    {
        fields["Code"] = code;
        return PostFormAsync(browser, MovePath, $"{MovePath}?handler=Move", fields);
    }

    [Fact]
    [Trait("AC", "AC-38.9")]
    public async Task The_security_page_shows_two_factor_as_on_with_the_recovery_codes_left_and_the_two_ways_to_change_it()
    {
        var (email, _, codes, browser, _) = await SignedInMemberAsync(factory);
        using var session = browser;
        using var used = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(used, LoginUrl, email, Password);
        using var spent = await PostRecoveryCodeAsync(used, login.Headers.Location!, codes[0]);

        var html = await browser.GetStringAsync("/account/security");

        Assert.Contains("Two-factor sign-in", html);
        Assert.Contains(">On<", html);
        Assert.Contains("Required for every member. It cannot be switched off.", html);
        Assert.Contains("9 left", html);
        Assert.Contains("Move to a new phone", html);
        Assert.Contains("Make new recovery codes", html);
    }

    [Fact]
    [Trait("AC", "AC-38.9")]
    [Trait("AC", "AC-38.10")]
    [Trait("AC", "AC-38.11")]
    public async Task Moving_to_a_new_phone_needs_the_password_and_a_code_then_swaps_the_key_and_keeps_this_browser_signed_in()
    {
        var (email, id, _, browser, _) = await SignedInMemberAsync(factory);
        using var session = browser;
        var oldKey = await StoredKeyAsync(email);
        var (newKey, fields) = await ReachNewPhoneAsync(email, browser);
        Assert.NotEqual(oldKey, newKey);
        // Nothing has changed until the new phone shows a correct code.
        Assert.Equal(oldKey, await StoredKeyAsync(email));

        // The code of the new app is for the same 30-second step as the one just used for the old: both must work.
        using var moved = await FinishMoveAsync(browser, fields, CodeForKey(factory, newKey));

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Contains("Two-factor sign-in moved to your new phone", await moved.Content.ReadAsStringAsync());
        Assert.Equal(newKey, await StoredKeyAsync(email));
        Assert.Contains(AuditAction.TwoFactorMoved, await AuditActionsAsync(factory, id));
        Assert.Single(await AuditActionsAsync(factory, id), action => action == AuditAction.TwoFactorMoved);
        Assert.StartsWith(OAuthFlow.RedirectUri, (await AuthorizeLocationAsync(browser))!.AbsoluteUri);
        // The old phone no longer signs in; the new one does.
        using var other = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(other, LoginUrl, email, Password);
        var nextStep = Totp.StepOf(factory.AuthenticatorClock.GetUtcNow()) + 1;
        using var oldPhone = await PostCodeAsync(other, login.Headers.Location!, Totp.Code(Totp.DecodeBase32(oldKey!)!, nextStep));
        Assert.Equal(HttpStatusCode.OK, oldPhone.StatusCode);
        using var newPhone = await PostCodeAsync(other, login.Headers.Location!, Totp.Code(Totp.DecodeBase32(newKey)!, nextStep));
        Assert.Equal(HttpStatusCode.Redirect, newPhone.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-38.10")]
    [Trait("AC", "AC-38.7")]
    public async Task Moving_ends_the_other_sessions_and_the_trust_and_sends_an_email_without_secrets()
    {
        var (email, _, _, current, currentTokens) = await SignedInMemberAsync(factory);
        using var session = current;
        using var other = factory.CreateBrowser();
        var otherTokens = await OAuthFlow.SignInAsync(other, email, Password);
        using var trusted = factory.CreateBrowser();
        using var trustedLogin = await OAuthFlow.PostLoginAsync(trusted, LoginUrl, email, Password);
        using var trustedCode = await PostCodeAsync(trusted, trustedLogin.Headers.Location!, await NextCodeAsync(factory, email), trust: true);
        var (newKey, fields) = await ReachNewPhoneAsync(email, current);

        using var moved = await FinishMoveAsync(current, fields, CodeForKey(factory, newKey));
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);

        using var refreshOther = await SignOutKit.RefreshAsync(other, otherTokens);
        await SignOutKit.AssertInvalidGrantAsync(refreshOther);
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(other)).PathOf());
        // This browser stays signed in (its cookie was renewed), and signs the single-page app in again silently.
        Assert.StartsWith(OAuthFlow.RedirectUri, (await AuthorizeLocationAsync(current))!.AbsoluteUri);
        using var refreshCurrent = await SignOutKit.RefreshAsync(current, currentTokens);
        await SignOutKit.AssertInvalidGrantAsync(refreshCurrent);
        // The trusted browser is asked for a code again.
        using var again = await OAuthFlow.PostLoginAsync(trusted, LoginUrl, email, Password);
        Assert.Equal(TwoFactorPath, again.Headers.Location.PathOf());
        var mail = Assert.Single(await WaitForEmailsAsync(factory, email, "TwoFactorMoved"));
        Assert.Contains("two-factor", mail.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(newKey, mail.Body);
        Assert.DoesNotContain(Password, mail.Body);
    }

    [Fact]
    [Trait("AC", "AC-38.9")]
    [Trait("AC", "AC-32.7")]
    public async Task A_wrong_password_or_code_changes_nothing_and_counts_towards_the_lockout()
    {
        var (email, id, _, browser, _) = await SignedInMemberAsync(factory);
        using var session = browser;
        var oldKey = await StoredKeyAsync(email);

        using var wrongPassword = await ConfirmAsync(browser, MovePath, "Wrong-Password1!", await NextCodeAsync(factory, email));
        using var wrongCode = await ConfirmAsync(browser, MovePath, Password, WrongCode(await NextCodeAsync(factory, email)));

        foreach (var response in new[] { wrongPassword, wrongCode })
        {
            Assert.Contains(ConfirmFailedText, await response.Content.ReadAsStringAsync());
            Assert.DoesNotContain("<svg", await response.Content.ReadAsStringAsync());
        }

        Assert.Equal(oldKey, await StoredKeyAsync(email));
        // Two failures so far; both pages count into the same lockout, the third to fifth fail on the recovery-codes page.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var more = await ConfirmAsync(browser, CodesPath, Password, WrongCode(await NextCodeAsync(factory, email)));
        }

        Assert.Single(await AuditActionsAsync(factory, id), action => action == AuditAction.AccountLocked);
        using var locked = await ConfirmAsync(browser, MovePath, Password, await NextCodeAsync(factory, email));
        Assert.Contains(ConfirmFailedText, await locked.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-38.9")]
    [Trait("AC", "AC-38.11")]
    public async Task A_recovery_code_confirms_a_move_and_is_used_up()
    {
        var (_, id, codes, browser, _) = await SignedInMemberAsync(factory);
        using var session = browser;

        using var confirmed = await ConfirmAsync(browser, MovePath, Password, codes[0]);

        Assert.Contains("<svg", await confirmed.Content.ReadAsStringAsync());
        Assert.Equal([AuditAction.RecoveryCodeUsed], await AuditActionsAsync(factory, id));
        using var again = await ConfirmAsync(browser, MovePath, Password, codes[0]);
        Assert.Contains(ConfirmFailedText, await again.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-38.9")]
    public async Task The_new_phone_step_refuses_a_wrong_code_and_a_field_that_did_not_come_from_a_confirmed_move()
    {
        var (email, id, _, browser, _) = await SignedInMemberAsync(factory);
        using var session = browser;
        var oldKey = await StoredKeyAsync(email);
        var (newKey, fields) = await ReachNewPhoneAsync(email, browser);

        using var wrong = await FinishMoveAsync(browser, new Dictionary<string, string>(fields), WrongCode(CodeForKey(factory, newKey)));
        Assert.Contains(WrongCodeText, await wrong.Content.ReadAsStringAsync());

        // A key field made for the set-up page (no password was asked for it) cannot start a move.
        var protection = factory.Services.GetRequiredService<IDataProtectionProvider>();
        const string chosen = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP";
        var fromSetUp = protection.CreateProtector(CoreSuite.Api.Auth.SetupKeys.SetupPurpose).ToTimeLimitedDataProtector()
            .Protect($"{id}|{chosen}", DateTimeOffset.UtcNow.AddMinutes(5));
        var forged = new Dictionary<string, string>(fields) { ["SealedKey"] = fromSetUp };
        using var refused = await FinishMoveAsync(browser, forged, CodeForKey(factory, chosen));
        Assert.DoesNotContain("moved to your new phone", await refused.Content.ReadAsStringAsync());

        Assert.Equal(oldKey, await StoredKeyAsync(email));
        Assert.DoesNotContain(AuditAction.TwoFactorMoved, await AuditActionsAsync(factory, id));
    }

    [Fact]
    [Trait("AC", "AC-38.9")]
    public async Task The_change_pages_need_a_sign_in()
    {
        using var anonymous = factory.CreateBrowser();
        foreach (var path in new[] { MovePath, CodesPath })
        {
            using var refused = await anonymous.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
            Assert.Equal("/account/login", refused.Headers.Location.PathOf());
        }

        using var post = await PostFormAsync(anonymous, "/account/login", MovePath, new() { ["Password"] = Password, ["Code"] = "123456" });
        Assert.Equal("/account/login", post.Headers.Location.PathOf());
    }
}
