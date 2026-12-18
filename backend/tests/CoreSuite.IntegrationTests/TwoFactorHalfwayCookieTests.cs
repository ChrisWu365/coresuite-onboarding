using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The cookie of the password step (slice 32) is tied to the account's security stamp: a password reset between the password and the
/// second step ends it, so a password that was already replaced cannot be turned into a sign-in.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TwoFactorHalfwayCookieTests(ApiFactory factory)
{
    private static async Task ResetPasswordAsync(ApiFactory factory, string email) =>
        await WithUserAsync(factory, email, async (users, user) => await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), NewPassword));

    private static Task<HttpResponseMessage> PostAsync(HttpClient browser, Uri url, string html, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = AntiforgeryTokenIn(html);
        return browser.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    [Fact]
    [Trait("AC", "AC-32.15")]
    [Trait("AC", "AC-38.2")]
    public async Task A_set_up_started_with_the_old_password_is_refused_after_a_reset_and_signs_nobody_in()
    {
        var (email, id) = await CreateUserAsync(factory, twoFactor: false);
        using var browser = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(browser, LoginUrl, email, AccountSecurityTests.Password);
        using var toSetup = await browser.GetAsync(login.Headers.Location);
        var setupUrl = toSetup.Headers.Location!;
        var html = await browser.GetStringAsync(setupUrl);
        var fields = HiddenFields(html);
        fields["Code"] = CodeForKey(factory, SetupKeyIn(html));

        await ResetPasswordAsync(factory, email);
        using var posted = await PostAsync(browser, setupUrl, html, fields);

        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.Equal("/account/login", posted.Headers.Location.PathOf());
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(browser)).PathOf());
        await using var scope = factory.Services.CreateAsyncScope();
        var user = (await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>().FindByIdAsync(id.ToString()))!;
        Assert.False(user.TwoFactorEnabled);
    }

    [Fact]
    [Trait("AC", "AC-32.15")]
    public async Task A_code_entered_after_a_reset_is_refused_and_signs_nobody_in()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(browser, LoginUrl, email, AccountSecurityTests.Password);
        var twoFactor = login.Headers.Location!;
        var html = await browser.GetStringAsync(twoFactor);
        var code = await NextCodeAsync(factory, email);

        await ResetPasswordAsync(factory, email);
        using var posted = await PostAsync(browser, twoFactor, html, new() { ["Code"] = code });

        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.Equal("/account/login", posted.Headers.Location.PathOf());
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(browser)).PathOf());
    }

    [Fact]
    [Trait("AC", "AC-32.15")]
    public async Task The_pages_of_the_second_step_send_a_stale_half_way_cookie_back_to_the_password_step()
    {
        var (email, _) = await CreateUserAsync(factory, twoFactor: false);
        using var browser = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(browser, LoginUrl, email, AccountSecurityTests.Password);
        await ResetPasswordAsync(factory, email);

        foreach (var path in new[] { TwoFactorPath, SetupPath })
        {
            using var page = await browser.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
            Assert.Equal("/account/login", page.Headers.Location.PathOf());
        }
    }
}
