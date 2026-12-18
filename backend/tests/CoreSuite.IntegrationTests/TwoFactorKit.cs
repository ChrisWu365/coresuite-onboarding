using System.Net;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.AccountKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Two-factor sign-in for tests (slice 32): codes from the stored key at a fresh step, the set-up and code pages driven the way a
/// browser does, and users who already have the second step. Everything is read from the database of the browser's own host, so a
/// derived host on the same database works too and no key is remembered in the test process.
/// </summary>
public static partial class TwoFactorKit
{
    public const string WrongCodeText = "That code did not work. Check your authenticator app and try again.";

    public const string ConfirmFailedText = "That password or code did not work. Try again.";

    public const string TwoFactorPath = "/account/two-factor";

    public const string SetupPath = "/account/setup-two-factor";

    public const string MovePath = "/account/move-two-factor";

    public const string CodesPath = "/account/recovery-codes";

    private static readonly ConditionalWeakTable<HttpClient, WebApplicationFactory<Program>> Owners = new();

    internal static void Remember(HttpClient browser, WebApplicationFactory<Program> factory) => Owners.AddOrUpdate(browser, factory);

    public static WebApplicationFactory<Program> FactoryOfBrowser(this HttpClient browser) => FactoryOf(browser);

    internal static WebApplicationFactory<Program> FactoryOf(HttpClient browser) =>
        Owners.TryGetValue(browser, out var factory) ? factory : throw new InvalidOperationException("Make the browser with factory.CreateBrowser().");

    /// <summary>The user gets the second step the way set-up would leave it, without a page: a key, the flag and ten recovery codes (not hashed yet: as the framework returns them).</summary>
    public static async Task<IReadOnlyList<string>> EnableAsync(ApiFactory factory, string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var user = (await users.FindByEmailAsync(email))!;
        Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
        Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded);
        return [.. (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10))!];
    }

    public static async Task<(string Email, Guid Id, IReadOnlyList<string> RecoveryCodes)> CreateMemberAsync(ApiFactory factory)
    {
        var (email, id) = await CreateUserAsync(factory, twoFactor: false);
        return (email, id, await EnableAsync(factory, email));
    }

    /// <summary>A code the server accepts now and has not accepted before: the clock moves on when this user's last step is today's.</summary>
    public static async Task<string> NextCodeAsync(WebApplicationFactory<Program> factory, string email)
    {
        var (key, last, clock) = await StateAsync(factory, email);
        var step = Totp.StepOf(clock.GetUtcNow());
        if (last >= step)
        {
            clock.Advance(TimeSpan.FromSeconds((last + 1 - step) * Totp.StepSeconds));
            step = last + 1;
        }

        return Totp.Code(key, step);
    }

    /// <summary>The code of the step <paramref name="offset"/> steps from the server's now, whether or not it was used.</summary>
    public static async Task<string> CodeAtAsync(WebApplicationFactory<Program> factory, string email, int offset)
    {
        var (key, _, clock) = await StateAsync(factory, email);
        return Totp.Code(key, Totp.StepOf(clock.GetUtcNow()) + offset);
    }

    /// <summary>A code for a key that is not stored yet (a set-up or a move in progress), for the server's current step.</summary>
    public static string CodeForKey(WebApplicationFactory<Program> factory, string base32Key) =>
        Totp.Code(Totp.DecodeBase32(base32Key.Replace(" ", string.Empty, StringComparison.Ordinal))!, Totp.StepOf(ClockOf(factory).GetUtcNow()));

    public static string WrongCode(string correct) => correct[..5] + (correct[5] == '0' ? '1' : '0');

    private static TestClock ClockOf(WebApplicationFactory<Program> factory) =>
        (TestClock)factory.Services.GetRequiredKeyedService<TimeProvider>(AuthenticatorCodes.ClockKey);

    private static async Task<(byte[] Key, long Last, TestClock Clock)> StateAsync(WebApplicationFactory<Program> factory, string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var user = (await users.FindByEmailAsync(email))!;
        var key = await users.GetAuthenticatorKeyAsync(user) ?? throw new InvalidOperationException($"{email} has no authenticator key.");
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var last = await db.AuthenticatorSteps.Where(step => step.UserId == user.Id).Select(step => (long?)step.LastStep).SingleOrDefaultAsync() ?? 0;
        return (Totp.DecodeBase32(key)!, last, ClockOf(factory));
    }

    /// <summary>Posts the password, then goes on to the second step the way a person would: a code, or the set-up when the user has none. Returns the response that leads on.</summary>
    public static async Task<HttpResponseMessage> LoginAsync(HttpClient browser, Uri loginUrl, string email, string password, bool trust = false) =>
        await CompleteSecondStepAsync(browser, await OAuthFlow.PostLoginAsync(browser, loginUrl, email, password), email, trust);

    public static async Task<HttpResponseMessage> CompleteSecondStepAsync(HttpClient browser, HttpResponseMessage login, string email, bool trust)
    {
        if (login.StatusCode != HttpStatusCode.Redirect || login.Headers.Location?.OriginalString.StartsWith(TwoFactorPath, StringComparison.Ordinal) != true)
        {
            return login;
        }

        var twoFactor = login.Headers.Location;
        var returnUrl = QueryHelpers.ParseQuery(Query(twoFactor)).TryGetValue("ReturnUrl", out var value) ? value.ToString() : "/";
        using var page = await browser.GetAsync(twoFactor);
        if (page.StatusCode == HttpStatusCode.Redirect)
        {
            using var setUp = await SetUpAsync(browser, page.Headers.Location!);
            Assert.Equal(HttpStatusCode.OK, setUp.StatusCode);
            return new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri(returnUrl, UriKind.RelativeOrAbsolute) } };
        }

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        return await PostCodeAsync(browser, twoFactor, await NextCodeAsync(FactoryOf(browser), email), trust);
    }

    public static Task<HttpResponseMessage> PostCodeAsync(HttpClient browser, Uri twoFactor, string code, bool trust = false)
    {
        var fields = new Dictionary<string, string> { ["Code"] = code };
        if (trust)
        {
            fields["TrustBrowser"] = "true";
        }

        return PostFormAsync(browser, twoFactor.OriginalString, twoFactor.OriginalString, fields);
    }

    public static Task<HttpResponseMessage> PostRecoveryCodeAsync(HttpClient browser, Uri twoFactor, string recoveryCode, bool trust = false)
    {
        var fields = new Dictionary<string, string> { ["RecoveryCode"] = recoveryCode, ["UseRecovery"] = "true" };
        if (trust)
        {
            fields["TrustBrowser"] = "true";
        }

        return PostFormAsync(browser, twoFactor.OriginalString, twoFactor.OriginalString, fields);
    }

    /// <summary>Reads the set-up page, enters the code of its key and posts it. Returns the answer (the recovery codes).</summary>
    public static async Task<HttpResponseMessage> SetUpAsync(HttpClient browser, Uri setupUrl)
    {
        var html = await browser.GetStringAsync(setupUrl);
        var fields = HiddenFields(html);
        fields["Code"] = CodeForKey(FactoryOf(browser), SetupKeyIn(html));
        return await PostFormAsync(browser, setupUrl.OriginalString, setupUrl.OriginalString, fields);
    }

    /// <summary>The key a set-up or move page shows, in its groups of four.</summary>
    public static string SetupKeyIn(string html)
    {
        var match = KeyElement().Match(html);
        Assert.True(match.Success, $"The page shows no element named Setup key: {html[html.IndexOf("<main", StringComparison.Ordinal)..]}");
        return match.Groups["key"].Value.Trim();
    }

    public static List<string> RecoveryCodesIn(string html)
    {
        var list = RecoveryList().Match(html);
        Assert.True(list.Success, "The page lists no recovery codes.");
        return [.. ListItem().Matches(list.Groups["items"].Value).Select(item => item.Groups["code"].Value)];
    }

    public static Dictionary<string, string> HiddenFields(string html)
    {
        var fields = new Dictionary<string, string>();
        foreach (Match tag in HiddenInput().Matches(html))
        {
            var name = NameAttribute().Match(tag.Value);
            if (name.Success && name.Groups["v"].Value != "__RequestVerificationToken")
            {
                fields[name.Groups["v"].Value] = WebUtility.HtmlDecode(ValueAttribute().Match(tag.Value).Groups["v"].Value);
            }
        }

        return fields;
    }

    /// <summary>The path of a redirect target, whether the server wrote it absolute (sign-in challenge) or relative (a page redirect).</summary>
    public static string PathOf(this Uri? location) => new Uri(new Uri("http://localhost"), location ?? throw new InvalidOperationException("The response has no Location.")).AbsolutePath;

    private static string Query(Uri relative) =>
        relative.OriginalString.IndexOf('?', StringComparison.Ordinal) is var at and >= 0 ? relative.OriginalString[at..] : string.Empty;

    public static string Plain(string recoveryCode) => recoveryCode.Replace("-", string.Empty, StringComparison.Ordinal);

    [GeneratedRegex("""<[^>]*aria-label="Setup key"[^>]*>(?<key>[^<]*)<""")]
    private static partial Regex KeyElement();

    [GeneratedRegex("""(?s)<ul[^>]*aria-label="Recovery codes"[^>]*>(?<items>.*?)</ul>""")]
    private static partial Regex RecoveryList();

    [GeneratedRegex("""<li[^>]*>\s*(?<code>[^<\s]+)\s*</li>""")]
    private static partial Regex ListItem();

    [GeneratedRegex("""<input[^>]*type="hidden"[^>]*>""")]
    private static partial Regex HiddenInput();

    [GeneratedRegex(@"name=""(?<v>[^""]*)""")]
    private static partial Regex NameAttribute();

    [GeneratedRegex(@"value=""(?<v>[^""]*)""")]
    private static partial Regex ValueAttribute();
}
