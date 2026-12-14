using System.Net;
using CoreSuite.Modules.Hr.EmailTemplates;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The security and startup log entries of Slice 18: what each says and, as important, what it never says.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class ObservabilityLogTests(ApiFactory factory)
{
    private const string ClientIp = "198.51.100.77";

    private static string Of(CapturedLog entry, string key) => entry.Values.TryGetValue(key, out var value) ? value ?? string.Empty : string.Empty;

    private HttpClient BrowserFrom(string ip)
    {
        var browser = factory.CreateBrowser();
        browser.DefaultRequestHeaders.Add(ClientAddressFilter.RemoteIpHeader, ip);
        return browser;
    }

    [Fact]
    [Trait("AC", "AC-18.5")]
    public void The_host_writes_one_startup_entry_with_version_environment_email_state_and_no_secret()
    {
        // Every host of the test process (the shared one and the derived ones) writes its own; each says the same.
        Assert.NotEmpty(factory.Logs.Startup);
        Assert.All(factory.Logs.Startup, AssertStartupEntry);
    }

    private void AssertStartupEntry(CapturedLog entry)
    {
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.StartsWith("CoreSuite API started", entry.Message, StringComparison.Ordinal);
        Assert.Equal("http://localhost:3000/", Of(entry, "ConverterUrl"));
        Assert.Equal("dev", Of(entry, "Version"));
        Assert.Equal("Development", Of(entry, "Environment"));
        Assert.Equal("off", Of(entry, "EmailState"));
        Assert.Contains("dev", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(factory.AdminPassword, entry.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(factory.DataEncryptionKey, entry.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(factory.KeysPath, entry.AllText, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-18.6")]
    public async Task A_failed_sign_in_writes_one_warning_with_the_client_ip_and_never_the_email_entered()
    {
        var unknown = $"nobody-{Guid.NewGuid():N}@coresuite.test";
        using var browser = BrowserFrom(ClientIp);
        using var capture = factory.Logs.Start();

        using var wrongPassword = await OAuthFlow.PostLoginAsync(browser, new Uri("/account/login", UriKind.Relative), ApiFactory.AdminEmail, "Wrong-Password1!");
        using var unknownAccount = await OAuthFlow.PostLoginAsync(browser, new Uri("/account/login", UriKind.Relative), unknown, "Wrong-Password1!");

        foreach (var response in new[] { wrongPassword, unknownAccount })
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Invalid email or password.", await response.Content.ReadAsStringAsync());
        }

        var failed = factory.Logs.Entries.Where(entry => entry.Category.EndsWith("LoginModel", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, failed.Count);
        Assert.All(failed, entry =>
        {
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.Equal(ClientIp, Of(entry, "ClientIp"));
            Assert.Contains(ClientIp, entry.Message, StringComparison.Ordinal);
        });
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.AllText.Contains(ApiFactory.AdminEmail, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.AllText.Contains(unknown, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("AC", "AC-18.6")]
    public async Task A_locked_out_attempt_keeps_the_lockout_entry_next_to_the_failed_sign_in_entry()
    {
        var email = $"locked-{Guid.NewGuid():N}@coresuite.test";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var created = await users.CreateAsync(new IdentityUser<Guid> { UserName = email, Email = email, EmailConfirmed = true }, AccountSecurityTests.Password);
            Assert.True(created.Succeeded);
        }

        using var browser = BrowserFrom(ClientIp);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await OAuthFlow.PostLoginAsync(browser, new Uri("/account/login", UriKind.Relative), email, "Wrong-Password1!");
            Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        }

        using var capture = factory.Logs.Start();
        using var locked = await OAuthFlow.PostLoginAsync(browser, new Uri("/account/login", UriKind.Relative), email, AccountSecurityTests.Password);

        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.Contains("Invalid email or password.", await locked.Content.ReadAsStringAsync());
        var entries = factory.Logs.Entries.Where(entry => entry.Category.EndsWith("LoginModel", StringComparison.Ordinal)).ToList();
        Assert.Contains(entries, entry => entry.Message.Contains("locked out", StringComparison.Ordinal));
        Assert.Contains(entries, entry => Of(entry, "ClientIp") == ClientIp);
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.AllText.Contains(email, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("AC", "AC-18.8")]
    public async Task An_unknown_candidate_link_writes_one_warning_with_the_reason_and_route_template_but_not_the_token()
    {
        var token = $"unknown-{Guid.NewGuid():N}";
        using var anonymous = factory.CreateClient();
        using var capture = factory.Logs.Start();

        using var response = await anonymous.GetAsync($"{PortalUrl}/{token}");
        using var hs = await anonymous.GetAsync($"/api/public/hs/{token}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, hs.StatusCode);
        var entries = factory.Logs.Entries.Where(entry => entry.Level == LogLevel.Warning && Of(entry, "Reason") == "link_not_found").ToList();
        Assert.Equal(["api/public/candidates/{token}", "api/public/hs/{token}"], entries.Select(entry => Of(entry, "Route")).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.AllText.Contains(token, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-18.8")]
    public async Task An_expired_candidate_link_writes_one_warning_with_the_expired_reason_and_not_the_token()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var anonymous = factory.CreateClient();
        var created = await CreateAsync(admin);
        var token = TokenOf(created);
        await factory.ExpireLinkAsync(created.Candidate.Id);
        using var capture = factory.Logs.Start();

        using var response = await anonymous.GetAsync($"{PortalUrl}/{token}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var entry = Assert.Single(factory.Logs.Entries, entry => Of(entry, "Reason") == "expired");
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("api/public/candidates/{token}", Of(entry, "Route"));
        Assert.DoesNotContain(factory.Logs.Entries, item => item.AllText.Contains(token, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-18.8")]
    public async Task A_valid_link_and_a_refusal_that_is_not_about_the_link_write_no_rejection_entry()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var anonymous = factory.CreateClient();
        var token = TokenOf(await CreateAsync(admin));
        using var capture = factory.Logs.Start();

        using var ok = await anonymous.GetAsync($"{PortalUrl}/{token}");
        using var notReady = await anonymous.GetAsync($"{PortalUrl}/{token}/agreement");

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, notReady.StatusCode);
        Assert.DoesNotContain(factory.Logs.Entries, entry => Of(entry, "Reason").Length > 0);
    }

    [Fact]
    [Trait("AC", "AC-18.2")]
    public async Task Every_send_path_tells_the_sender_its_template_key_and_a_test_email_says_so()
    {
        var email = $"kinds-{Guid.NewGuid():N}@example.com";
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

        var invited = $"invited-{Guid.NewGuid():N}@example.com";
        await CreateAsync(admin, email: invited, sendEmail: true);
        await factory.ActivateWorkerAsync(admin, email);
        await factory.DrainOutboxAsync();
        using var test = await EmailTemplateKit.TestEmailAsync(admin, EmailTemplateKey.HsNotification, "Docs", "Open {{Link}}");

        Assert.Equal(HttpStatusCode.OK, test.StatusCode);
        Assert.Contains(factory.EmailSender.Sent, mail => mail.To == invited && mail.Kind == "Invitation");
        Assert.Contains(factory.EmailSender.Sent, mail => mail.To == email && mail.Kind == "AgreementSigned");
        Assert.Contains(factory.EmailSender.Sent, mail => mail.To == email && mail.Kind == "OnboardingComplete");
        Assert.Contains(factory.EmailSender.Sent, mail => mail.Kind == "TemplateTest");
    }

    [Fact]
    [Trait("AC", "AC-18.4")]
    public async Task An_outbox_poll_writes_no_entry_per_sql_command()
    {
        // Started first, so the host's startup migrations stay outside the capture.
        await factory.DrainOutboxAsync();
        using var capture = factory.Logs.Start();

        // The worker polls every 5 s; one Information entry per command filled Loki with about 17,000 SQL entries a day.
        await factory.DrainOutboxAsync();

        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.Category == "Microsoft.EntityFrameworkCore.Database.Command");
    }
}
