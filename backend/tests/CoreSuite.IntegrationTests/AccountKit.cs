using System.Net;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Helpers for the account pages (slice 32): users, forms with their antiforgery token, emails, history rows.</summary>
internal static partial class AccountKit
{
    public const string Rule = "At least 8 characters. Avoid common passwords and your email address.";

    /// <summary>Longer than 8 characters, lower case only, not on the common list.</summary>
    public const string NewPassword = "plain-lowercase-phrase";

    public const string ResetSentText = "If an account exists for this address, we have sent a link.";

    public const string InvalidLinkText = "This link is no longer valid";

    public const string TooManyText = "Too many attempts. Wait a minute and try again.";

    public static readonly Uri LoginUrl = new("/account/login", UriKind.Relative);

    public static async Task<(string Email, Guid Id)> CreateUserAsync(ApiFactory factory, string password = AccountSecurityTests.Password, string? emailPrefix = null, bool twoFactor = true)
    {
        var email = $"{emailPrefix ?? "acct"}-{Guid.NewGuid():N}@coresuite.test";
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var user = new IdentityUser<Guid> { UserName = email, Email = email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        if (twoFactor)
        {
            // Every member has the second step; set-up is the subject of its own tests (and writes a history row these tests do not expect).
            await TwoFactorKit.EnableAsync(factory, email);
        }

        return (email, user.Id);
    }

    /// <summary>Runs <paramref name="act"/> on the stored user, as another browser or an administrator's tool would.</summary>
    public static async Task WithUserAsync(ApiFactory factory, string email, Func<UserManager<IdentityUser<Guid>>, IdentityUser<Guid>, Task<IdentityResult>> act)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        Assert.True((await act(users, (await users.FindByEmailAsync(email))!)).Succeeded);
    }

    public static async Task<HttpResponseMessage> PostFormAsync(HttpClient browser, string formUrl, string postUrl, Dictionary<string, string> fields)
    {
        var html = await browser.GetStringAsync(formUrl);
        fields["__RequestVerificationToken"] = AntiforgeryField().Match(html).Groups[1].Value;
        Assert.True(fields["__RequestVerificationToken"].Length > 0, $"No form with an antiforgery token at {formUrl}: {html[html.IndexOf("<main", StringComparison.Ordinal)..]}");
        return await browser.PostAsync(postUrl, new FormUrlEncodedContent(fields));
    }

    public static Task<HttpResponseMessage> PostForgotAsync(HttpClient browser, string email) =>
        PostFormAsync(browser, "/account/forgot-password", "/account/forgot-password", new() { ["Email"] = email });

    public static Task<HttpResponseMessage> PostResetAsync(HttpClient browser, Uri link, string password, string? confirm = null)
    {
        var query = QueryHelpers.ParseQuery(link.Query);
        // The token comes from a page that always has a form: the link's own page has none once the link is spent.
        return PostFormAsync(browser, "/account/forgot-password", "/account/reset-password", new()
        {
            ["UserId"] = query["userId"].ToString(),
            ["Token"] = query["token"].ToString(),
            ["NewPassword"] = password,
            ["ConfirmPassword"] = confirm ?? password,
        });
    }

    public static Task<HttpResponseMessage> PostChangeAsync(HttpClient browser, string current, string password, string? confirm = null) =>
        PostFormAsync(browser, "/account/change-password", "/account/change-password", new()
        {
            ["CurrentPassword"] = current,
            ["NewPassword"] = password,
            ["ConfirmPassword"] = confirm ?? password,
        });


    /// <summary>A member with the second step, signed in through the browser flow (a session cookie and tokens).</summary>
    public static async Task<(string Email, Guid Id, IReadOnlyList<string> Codes, HttpClient Browser, TokenResponse Tokens)> SignedInMemberAsync(ApiFactory factory)
    {
        var (email, id, codes) = await TwoFactorKit.CreateMemberAsync(factory);
        var browser = factory.CreateBrowser();
        return (email, id, codes, browser, await OAuthFlow.SignInAsync(browser, email, AccountSecurityTests.Password));
    }

    /// <summary>The password-and-code confirmation of the change pages (move, new recovery codes).</summary>
    public static Task<HttpResponseMessage> ConfirmAsync(HttpClient browser, string path, string password, string code) =>
        PostFormAsync(browser, path, path, new() { ["Password"] = password, ["Code"] = code });

    public static string AntiforgeryTokenIn(string html) => AntiforgeryField().Match(html).Groups[1].Value;

    /// <summary>
    /// Waits until everything queued before now has been handled. The channel has one reader and works in order, so once a marker
    /// email queued now is out, an earlier email was either sent or will never be: a test can then assert that none was sent.
    /// </summary>
    public static async Task DrainEmailQueueAsync(ApiFactory factory)
    {
        var marker = $"marker-{Guid.NewGuid():N}@coresuite.test";
        factory.Services.GetRequiredService<AccountEmailChannel>().Enqueue(new AccountEmail("PasswordReset", marker, "marker", "marker"));
        Assert.Single(await WaitForEmailsAsync(factory, marker, "PasswordReset"));
    }
    /// <summary>The page with its per-request antiforgery token removed, so two answers can be compared.</summary>
    public static string Normalized(string html) => AntiforgeryValue().Replace(html, string.Empty);

    /// <summary>Waits for the background sender to deliver <paramref name="count"/> emails of <paramref name="kind"/> to <paramref name="to"/>.</summary>
    public static async Task<List<SentEmail>> WaitForEmailsAsync(ApiFactory factory, string to, string kind, int count = 1)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var found = factory.EmailSender.Sent.Where(mail => mail.To == to && mail.Kind == kind).ToList();
            if (found.Count >= count || DateTime.UtcNow > deadline)
            {
                return found;
            }

            await Task.Delay(25);
        }
    }

    public static async Task UntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(25);
        }
    }

    public static async Task<Uri> WaitForResetLinkAsync(ApiFactory factory, string email)
    {
        var mail = Assert.Single(await WaitForEmailsAsync(factory, email, "PasswordReset"));
        return LinkOf(mail);
    }

    public static Uri LinkOf(SentEmail mail)
    {
        var match = ResetLink().Match(mail.Body);
        Assert.True(match.Success, "The email holds no reset link.");
        return new Uri(match.Value);
    }

    /// <summary>Where the authorize endpoint sends a browser with this cookie: the SPA callback (a code) or the sign-in page.</summary>
    public static async Task<Uri?> AuthorizeLocationAsync(HttpClient browser)
    {
        var url = QueryHelpers.AddQueryString("/connect/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = OAuthFlow.ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = OAuthFlow.RedirectUri,
            ["scope"] = OAuthFlow.Scope,
            ["state"] = "s",
            ["code_challenge"] = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM",
            ["code_challenge_method"] = "S256",
        });
        using var response = await browser.GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location;
    }

    public static async Task<List<AuditAction>> AuditActionsAsync(ApiFactory factory, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        return await db.AuditLogs.Where(row => row.UserId == userId).OrderBy(row => row.OccurredAt).Select(row => row.Action).ToListAsync();
    }

    public static void UseAddress(this HttpClient client, string address) =>
        client.DefaultRequestHeaders.Add(ClientAddressFilter.RemoteIpHeader, address);

    public static void AssertAccountHeaders(HttpResponseMessage response)
    {
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();

    [GeneratedRegex("(?<=name=\"__RequestVerificationToken\" type=\"hidden\" value=\")[^\"]+")]
    private static partial Regex AntiforgeryValue();

    [GeneratedRegex(@"https?://[^\s]+/account/reset-password\?[^\s]+")]
    private static partial Regex ResetLink();
}
