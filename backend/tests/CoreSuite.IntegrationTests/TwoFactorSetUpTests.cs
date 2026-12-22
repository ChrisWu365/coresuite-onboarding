using System.Net;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Setting up two-factor sign-in, and the rule that nobody gets a token without it (slice 32).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TwoFactorSetUpTests(ApiFactory factory)
{
    private async Task<(string Email, Guid Id, HttpClient Browser, Uri SetupUrl)> ReachSetUpAsync(SystemRole? role = null)
    {
        var user = await factory.CreateMemberAsync(DefaultTenant.Id, role ?? SystemRole.Member);
        var browser = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(browser, LoginUrl, user.Email, user.Password);
        using var toSetup = await browser.GetAsync(login.Headers.Location);
        return (user.Email, user.Id, browser, toSetup.Headers.Location!);
    }

    [Fact]
    [Trait("AC", "AC-38.2")]
    public async Task A_member_without_two_factor_is_sent_to_set_it_up_and_gets_no_code_or_cookie_before()
    {
        foreach (var role in new[] { SystemRole.Member, SystemRole.Owner })
        {
            var user = await factory.CreateMemberAsync(DefaultTenant.Id, role);
            using var browser = factory.CreateBrowser();

            using var login = await OAuthFlow.PostLoginAsync(browser, LoginUrl, user.Email, user.Password);

            Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
            Assert.Equal(TwoFactorPath, login.Headers.Location.PathOf());
            // The password alone signs nobody in: no sign-in cookie, so nothing for the authorize endpoint to turn into a code.
            Assert.DoesNotContain(login.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith(".AspNetCore.Identity.Application", StringComparison.Ordinal));
            Assert.Equal("/account/login", (await AuthorizeLocationAsync(browser)).PathOf());
            using var toSetup = await browser.GetAsync(login.Headers.Location);
            Assert.Equal(HttpStatusCode.Redirect, toSetup.StatusCode);
            Assert.Equal(SetupPath, toSetup.Headers.Location.PathOf());
            using var page = await browser.GetAsync(toSetup.Headers.Location);
            var html = await page.Content.ReadAsStringAsync();
            Assert.Contains("Set up two-factor sign-in", html);
            Assert.Contains("<svg", html);
            Assert.Equal(32, SetupKeyIn(html).Replace(" ", string.Empty, StringComparison.Ordinal).Length);
            AssertAccountHeaders(page);
        }
    }

    [Fact]
    [Trait("AC", "AC-38.1")]
    [Trait("AC", "AC-38.11")]
    public async Task A_correct_code_turns_it_on_shows_ten_recovery_codes_once_and_signs_in()
    {
        var (email, id, browser, setupUrl) = await ReachSetUpAsync();
        using var session = browser;

        using var done = await SetUpAsync(browser, setupUrl);

        var html = await done.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Contains("Your recovery codes", html);
        Assert.Contains("I have stored my recovery codes", html);
        Assert.Contains("Continue to CoreSuite", html);
        var codes = RecoveryCodesIn(html);
        Assert.Equal(10, codes.Count);
        Assert.Equal(10, codes.Distinct().Count());
        AssertAccountHeaders(done);
        Assert.Equal([AuditAction.TwoFactorEnabled], await AuditActionsAsync(factory, id));
        // Signed in fully now, and the page cannot be used again to start over.
        Assert.StartsWith(OAuthFlow.RedirectUri, (await AuthorizeLocationAsync(browser))!.AbsoluteUri);
        using var again = await browser.GetAsync(setupUrl);
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        Assert.True(await db.Users.Where(user => user.Email == email).Select(user => user.TwoFactorEnabled).SingleAsync());
        // The recovery codes are shown once: asking again for the same page shows none.
        using var reload = await browser.GetAsync(setupUrl);
        Assert.DoesNotContain(codes[0], await reload.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-38.1")]
    public async Task A_wrong_code_switches_nothing_on_and_stores_no_key()
    {
        var (email, id, browser, setupUrl) = await ReachSetUpAsync();
        using var session = browser;
        var html = await browser.GetStringAsync(setupUrl);
        var fields = HiddenFields(html);
        fields["Code"] = WrongCode(CodeForKey(browser.FactoryOfBrowser(), SetupKeyIn(html)));

        using var refused = await PostFormAsync(browser, setupUrl.OriginalString, setupUrl.OriginalString, fields);

        Assert.Contains(WrongCodeText, await refused.Content.ReadAsStringAsync());
        Assert.Empty(await AuditActionsAsync(factory, id));
        Assert.Equal(0, await StoredTokenCountAsync(id));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        Assert.False(await db.Users.Where(user => user.Email == email).Select(user => user.TwoFactorEnabled).SingleAsync());
    }

    [Fact]
    [Trait("AC", "AC-38.1")]
    public async Task A_key_field_that_expired_or_was_made_for_another_purpose_or_user_is_refused()
    {
        var (_, id, browser, setupUrl) = await ReachSetUpAsync();
        using var session = browser;
        var protection = factory.Services.GetRequiredService<IDataProtectionProvider>();
        const string key = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP";
        string Seal(string purpose, Guid user, DateTimeOffset expires) =>
            protection.CreateProtector(purpose).ToTimeLimitedDataProtector().Protect($"{user}|{key}", expires);
        var sealedKeys = new[]
        {
            Seal(CoreSuite.Api.Auth.SetupKeys.SetupPurpose, id, DateTimeOffset.UtcNow.AddMinutes(-1)),
            Seal(CoreSuite.Api.Auth.SetupKeys.MovePurpose, id, DateTimeOffset.UtcNow.AddMinutes(10)),
            Seal(CoreSuite.Api.Auth.SetupKeys.SetupPurpose, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(10)),
        };

        foreach (var sealedKey in sealedKeys)
        {
            var fields = HiddenFields(await browser.GetStringAsync(setupUrl));
            fields["SealedKey"] = sealedKey;
            fields["Code"] = CodeForKey(browser.FactoryOfBrowser(), key);

            using var refused = await PostFormAsync(browser, setupUrl.OriginalString, setupUrl.OriginalString, fields);

            Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
            Assert.Equal(0, await StoredTokenCountAsync(id));
        }

        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Empty(await AuditActionsAsync(factory, id));
        Assert.False((await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.SingleAsync(user => user.Id == id)).TwoFactorEnabled);
    }

    [Fact]
    [Trait("AC", "AC-38.12")]
    public async Task The_stored_key_is_encrypted_and_the_recovery_codes_are_only_hashes()
    {
        var (_, id, browser, setupUrl) = await ReachSetUpAsync();
        using var session = browser;
        var html = await browser.GetStringAsync(setupUrl);
        var key = SetupKeyIn(html).Replace(" ", string.Empty, StringComparison.Ordinal);
        var fields = HiddenFields(html);
        fields["Code"] = CodeForKey(browser.FactoryOfBrowser(), key);
        using var done = await PostFormAsync(browser, setupUrl.OriginalString, setupUrl.OriginalString, fields);
        var codes = RecoveryCodesIn(await done.Content.ReadAsStringAsync());

        // Read as a copy of the database would be: straight from the table, with no application key.
        var rows = await StoredTokensAsync(id);

        var stored = Assert.Single(rows, row => row.Name == "AuthenticatorKey").Value;
        Assert.DoesNotContain(key, stored);
        Assert.NotEqual(key, stored);
        var hashes = Assert.Single(rows, row => row.Name == "RecoveryCodes").Value.Split(';');
        Assert.Equal(10, hashes.Length);
        // Base64 of a keyed HMAC-SHA-256 (the field protector's blind index), not a plain hash of the code.
        Assert.All(hashes, hash => Assert.Matches("^[A-Za-z0-9+/]{43}=$", hash));
        Assert.All(codes, code => Assert.DoesNotContain(Plain(code), string.Join(';', hashes)));
        // Identity's own token names are kept: deploy/reset-two-factor.sql deletes exactly these rows.
        Assert.All(rows, row => Assert.Equal("[AspNetUserStore]", row.Provider));
    }

    [Fact]
    [Trait("AC", "AC-38.3")]
    public async Task A_session_from_before_the_second_step_was_required_gets_no_new_token()
    {
        var user = await factory.CreateMemberAsync(DefaultTenant.Id, SystemRole.Member);
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, user.Email, user.Password);
        // The state of a session made before this slice: signed in, cookie valid, no second step on the account (the stamp is untouched).
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            await db.Users.Where(row => row.Id == user.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.TwoFactorEnabled, false));
        }

        using var refresh = await SignOutKit.RefreshAsync(browser, tokens);
        var cookieStillSignedIn = await AuthorizeLocationAsync(browser);

        await SignOutKit.AssertInvalidGrantAsync(refresh);
        Assert.Equal("/account/login", cookieStillSignedIn.PathOf());
    }

    [Fact]
    [Trait("AC", "AC-38.9")]
    [Trait("AC", "AC-34.24")]
    public async Task No_member_facing_route_or_page_switches_two_factor_off_only_the_platform_reset_does()
    {
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>().Select(endpoint => "/" + endpoint.RoutePattern.RawText!.ToLowerInvariant().TrimStart('/')).ToList();
        var relevant = routes.Where(route => route.Contains("two-factor", StringComparison.Ordinal) || route.Contains("recovery", StringComparison.Ordinal)
            || route.Contains("authenticator", StringComparison.Ordinal) || route.Contains("2fa", StringComparison.Ordinal)).Order().ToList();
        // The one route that switches two-factor off (AC-34.24): a platform administrator resets a member's second step, with a reason, one history
        // row, a new security stamp that ends every session, and an email to the member. No company role reaches it and no member can use it on themselves.
        const string PlatformReset = "/api/platform/tenants/{id}/members/{userid:guid}/two-factor-reset";
        Assert.Equal(
            ["/account/move-two-factor", "/account/recovery-codes", "/account/setup-two-factor", "/account/two-factor", PlatformReset], relevant);

        var user = await factory.CreateMemberAsync(DefaultTenant.Id, SystemRole.Member);
        using var browser = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(browser, user.Email, user.Password);
        var page = await browser.GetStringAsync("/account/security");
        var security = page[page.IndexOf("<main", StringComparison.Ordinal)..];
        Assert.Contains("Required for every member. It cannot be switched off.", security);
        Assert.DoesNotContain("Turn off", security, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Disable", security, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<int> StoredTokenCountAsync(Guid userId) => (await StoredTokensAsync(userId)).Count;

    private async Task<List<(string Provider, string Name, string Value)>> StoredTokensAsync(Guid userId)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""SELECT "LoginProvider", "Name", "Value" FROM identity."AspNetUserTokens" WHERE "UserId" = @id""", connection);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<(string, string, string)>();
        while (await reader.ReadAsync())
        {
            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }

        return rows;
    }
}
