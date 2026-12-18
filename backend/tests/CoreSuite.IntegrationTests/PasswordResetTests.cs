using System.Net;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static CoreSuite.IntegrationTests.AccountKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Forgot and reset password (slice 32): no account leak, one link once, for one hour, until the password changes.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PasswordResetTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-32.1")]
    public async Task An_account_gets_a_reset_email_whose_link_carries_the_user_id_and_a_token_but_not_the_address()
    {
        var (email, id) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();

        using var response = await PostForgotAsync(browser, email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(ResetSentText, await response.Content.ReadAsStringAsync());
        var mail = Assert.Single(await WaitForEmailsAsync(factory, email, "PasswordReset"));
        var link = LinkOf(mail);
        Assert.Equal("/account/reset-password", link.AbsolutePath);
        Assert.Contains($"userId={id}", link.Query);
        Assert.Contains("token=", link.Query);
        Assert.DoesNotContain(email, link.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@", link.ToString());
    }

    [Fact]
    [Trait("AC", "AC-32.2")]
    public async Task An_unknown_address_gets_the_same_page_and_status_and_no_email()
    {
        var (known, _) = await CreateUserAsync(factory);
        var unknown = $"nobody-{Guid.NewGuid():N}@coresuite.test";
        using var browser = factory.CreateBrowser();

        using var forKnown = await PostForgotAsync(browser, known);
        using var forUnknown = await PostForgotAsync(browser, unknown);

        Assert.Equal(forKnown.StatusCode, forUnknown.StatusCode);
        Assert.Equal(Normalized(await forKnown.Content.ReadAsStringAsync()), Normalized(await forUnknown.Content.ReadAsStringAsync()));
        await WaitForEmailsAsync(factory, known, "PasswordReset");
        await DrainEmailQueueAsync(factory);
        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.To == unknown);
    }

    [Fact]
    [Trait("AC", "AC-32.2")]
    public async Task The_request_does_not_wait_for_the_email_to_be_sent()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        var gate = new TaskCompletionSource();
        factory.EmailSender.BeforeSend = () => gate.Task;
        try
        {
            var request = PostForgotAsync(browser, email);
            var finished = await Task.WhenAny(request, Task.Delay(TimeSpan.FromSeconds(8)));

            // The sender is still blocked on the gate, so a request that awaited it could not have answered.
            Assert.Same(request, finished);
            using var response = await request;
            Assert.Contains(ResetSentText, await response.Content.ReadAsStringAsync());
        }
        finally
        {
            gate.TrySetResult();
            factory.EmailSender.BeforeSend = null;
        }

        Assert.Single(await WaitForEmailsAsync(factory, email, "PasswordReset"));
    }

    [Fact]
    [Trait("AC", "AC-32.3")]
    [Trait("AC", "AC-32.16")]
    public async Task A_valid_link_changes_the_password_ends_a_lockout_revokes_refresh_tokens_and_sends_a_notice()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, email, AccountSecurityTests.Password);
        using var locking = factory.CreateBrowser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await OAuthFlow.PostLoginAsync(locking, LoginUrl, email, "Wrong-Password1!");
        }

        using var asked = await PostForgotAsync(browser, email);
        var link = await WaitForResetLinkAsync(factory, email);
        using var reset = await PostResetAsync(browser, link, NewPassword);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Contains("Password changed", await reset.Content.ReadAsStringAsync());
        using var signIn = factory.CreateBrowser();
        using var old = await OAuthFlow.PostLoginAsync(signIn, LoginUrl, email, AccountSecurityTests.Password);
        Assert.Equal(HttpStatusCode.OK, old.StatusCode);
        using var fresh = await OAuthFlow.PostLoginAsync(signIn, LoginUrl, email, NewPassword);
        Assert.Equal(HttpStatusCode.Redirect, fresh.StatusCode);
        using var refresh = await SignOutKit.RefreshAsync(browser, tokens);
        await SignOutKit.AssertInvalidGrantAsync(refresh);
        var notice = Assert.Single(await WaitForEmailsAsync(factory, email, "PasswordChanged"));
        Assert.DoesNotContain(NewPassword, notice.Body);
        Assert.DoesNotContain("token=", notice.Body);
        Assert.DoesNotContain("reset-password?", notice.Body);
    }

    [Fact]
    [Trait("AC", "AC-32.4")]
    public async Task A_link_works_once_and_a_used_one_is_refused_with_a_way_to_ask_again()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        using var asked = await PostForgotAsync(browser, email);
        var link = await WaitForResetLinkAsync(factory, email);
        using var first = await PostResetAsync(browser, link, NewPassword);
        Assert.Contains("Password changed", await first.Content.ReadAsStringAsync());

        using var again = await PostResetAsync(browser, link, "another-lowercase-phrase");
        using var open = await browser.GetAsync(link.PathAndQuery);

        foreach (var response in new[] { again, open })
        {
            var html = await response.Content.ReadAsStringAsync();
            Assert.Contains(InvalidLinkText, html);
            Assert.Contains("/account/forgot-password", html);
        }
    }

    [Fact]
    [Trait("AC", "AC-32.4")]
    public async Task Two_requests_with_the_same_link_at_once_change_the_password_only_once()
    {
        var (email, id) = await CreateUserAsync(factory);
        using var first = factory.CreateBrowser();
        using var second = factory.CreateBrowser();
        using var asked = await PostForgotAsync(first, email);
        var link = await WaitForResetLinkAsync(factory, email);

        var responses = await Task.WhenAll(PostResetAsync(first, link, NewPassword), PostResetAsync(second, link, "another-lowercase-phrase"));

        var pages = new List<string>();
        foreach (var response in responses)
        {
            pages.Add(await response.Content.ReadAsStringAsync());
            response.Dispose();
        }

        Assert.Equal(1, pages.Count(page => page.Contains("Password changed", StringComparison.Ordinal)));
        Assert.Equal(1, pages.Count(page => page.Contains(InvalidLinkText, StringComparison.Ordinal)));
        Assert.Equal([AuditAction.PasswordReset], await AuditActionsAsync(factory, id));
    }

    [Fact]
    [Trait("AC", "AC-32.4")]
    public async Task An_altered_link_and_a_link_older_than_the_last_password_change_are_refused()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        using var asked = await PostForgotAsync(browser, email);
        var link = await WaitForResetLinkAsync(factory, email);
        var altered = new Uri(link.ToString()[..^4] + "AAAA");

        using var alteredAttempt = await PostResetAsync(browser, altered, NewPassword);
        Assert.Contains(InvalidLinkText, await alteredAttempt.Content.ReadAsStringAsync());

        // The password changes some other way (change page, administrator): the link was issued before it.
        await WithUserAsync(factory, email, (users, user) => users.ChangePasswordAsync(user, AccountSecurityTests.Password, "Aa1!changed-elsewhere"));
        using var late = await PostResetAsync(browser, link, NewPassword);
        Assert.Contains(InvalidLinkText, await late.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-32.4")]
    public void The_reset_token_lives_for_one_hour()
    {
        var options = factory.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;

        Assert.Equal(TimeSpan.FromHours(1), options.TokenLifespan);
    }

    [Fact]
    [Trait("AC", "AC-32.5")]
    public async Task A_failing_email_shows_the_same_page_and_the_failure_is_logged_without_the_address()
    {
        var (email, _) = await CreateUserAsync(factory, emailPrefix: RecordingEmailSender.FailingRecipientMarker);
        using var capture = factory.Logs.Start();
        using var browser = factory.CreateBrowser();
        var attemptsBefore = factory.EmailSender.Attempts;

        using var response = await PostForgotAsync(browser, email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(ResetSentText, await response.Content.ReadAsStringAsync());
        await UntilAsync(() => factory.EmailSender.Attempts > attemptsBefore);
        await UntilAsync(() => factory.Logs.Entries.Any(entry => entry.Category.Contains("AccountEmail")));
        var entry = Assert.Single(factory.Logs.Entries, entry => entry.Category.Contains("AccountEmail"));
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Warning, entry.Level);
        foreach (var logged in factory.Logs.Entries)
        {
            Assert.DoesNotContain(email, logged.AllText, StringComparison.OrdinalIgnoreCase);
        }
    }
}
