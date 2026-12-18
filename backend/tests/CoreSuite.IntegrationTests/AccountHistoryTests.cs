using System.Net;
using CoreSuite.Modules.Identity.Security;
using static CoreSuite.IntegrationTests.AccountKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Account history and privacy of the account pages (slice 32).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class AccountHistoryTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-32.12")]
    public async Task A_reset_a_change_and_a_lockout_each_write_one_history_row()
    {
        var (email, id) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        using var asked = await PostForgotAsync(browser, email);
        var link = await WaitForResetLinkAsync(factory, email);
        using var reset = await PostResetAsync(browser, link, NewPassword);
        Assert.Equal([AuditAction.PasswordReset], await AuditActionsAsync(factory, id));

        using var current = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(current, email, NewPassword);
        using var change = await PostChangeAsync(current, NewPassword, "another-lowercase-phrase");
        Assert.Equal([AuditAction.PasswordReset, AuditAction.PasswordChanged], await AuditActionsAsync(factory, id));

        // Five wrong passwords lock the account; the attempts during the lockout are not new lockouts.
        using var guesser = factory.CreateBrowser();
        for (var attempt = 0; attempt < 7; attempt++)
        {
            using var wrong = await OAuthFlow.PostLoginAsync(guesser, LoginUrl, email, "Wrong-Password1!");
        }

        var actions = await AuditActionsAsync(factory, id);
        Assert.Equal(1, actions.Count(action => action == AuditAction.AccountLocked));
        Assert.Equal(3, actions.Count);
    }

    [Fact]
    [Trait("AC", "AC-32.12")]
    public async Task A_refused_attempt_writes_no_history_row()
    {
        var (email, id) = await CreateUserAsync(factory);
        using var current = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(current, email, AccountSecurityTests.Password);

        using var wrongCurrent = await PostChangeAsync(current, "Wrong-Password1!", NewPassword);
        using var tooCommon = await PostChangeAsync(current, AccountSecurityTests.Password, "qwerty123456");

        Assert.Empty(await AuditActionsAsync(factory, id));
    }

    [Fact]
    [Trait("AC", "AC-32.13")]
    public async Task Every_account_page_is_not_stored_and_sends_no_referrer()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        using var asked = await PostForgotAsync(browser, email);
        var link = await WaitForResetLinkAsync(factory, email);
        using var signedIn = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(signedIn, email, AccountSecurityTests.Password);

        var responses = new List<HttpResponseMessage>
        {
            await browser.GetAsync("/account/login"),
            await browser.GetAsync("/account/forgot-password"),
            asked,
            await browser.GetAsync(link.PathAndQuery),
            await browser.GetAsync("/account/reset-password?userId=x&token=y"),
            await signedIn.GetAsync("/account/security"),
            await signedIn.GetAsync("/account/change-password"),
            await browser.GetAsync("/account/security"),
        };
        try
        {
            foreach (var response in responses)
            {
                AssertAccountHeaders(response);
            }
        }
        finally
        {
            responses.Where(response => response != asked).ToList().ForEach(response => response.Dispose());
        }
    }

    [Fact]
    [Trait("AC", "AC-32.5")]
    [Trait("AC", "AC-32.12")]
    public async Task No_log_entry_of_the_reset_and_change_flows_holds_a_password_a_token_or_an_address()
    {
        var (email, _) = await CreateUserAsync(factory);
        var (failing, _) = await CreateUserAsync(factory, emailPrefix: RecordingEmailSender.FailingRecipientMarker);
        using var capture = factory.Logs.Start();
        using var browser = factory.CreateBrowser();

        using var asked = await PostForgotAsync(browser, email);
        using var askedFailing = await PostForgotAsync(browser, failing);
        var link = await WaitForResetLinkAsync(factory, email);
        using var refused = await PostResetAsync(browser, link, "qwerty123456");
        using var reset = await PostResetAsync(browser, link, NewPassword);
        using var again = await PostResetAsync(browser, link, "another-lowercase-phrase");
        using var current = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(current, email, NewPassword);
        using var wrong = await PostChangeAsync(current, "Wrong-Password1!", "second-lowercase-phrase");
        using var changed = await PostChangeAsync(current, NewPassword, "second-lowercase-phrase");
        await WaitForEmailsAsync(factory, email, "PasswordChanged", 2);
        await UntilAsync(() => factory.Logs.Entries.Any(entry => entry.Category.Contains("AccountEmail")));
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        var token = System.Web.HttpUtility.UrlDecode(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(link.Query)["token"].ToString());
        var forbidden = new[] { email, failing, token, NewPassword, "second-lowercase-phrase", "another-lowercase-phrase", "qwerty123456", AccountSecurityTests.Password };
        var entries = factory.Logs.Entries.ToList();
        Assert.NotEmpty(entries);
        foreach (var entry in entries)
        {
            foreach (var value in forbidden)
            {
                Assert.False(entry.AllText.Contains(value, StringComparison.OrdinalIgnoreCase), $"A value appears in a {entry.Level} entry of {entry.Category}: {entry.Message}");
            }
        }
    }
}
