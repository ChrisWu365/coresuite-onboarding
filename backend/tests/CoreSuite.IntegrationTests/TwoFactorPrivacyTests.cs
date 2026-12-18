using System.Text.RegularExpressions;
using CoreSuite.Modules.Identity.Security;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>AC-18.9 for two-factor (slice 32): no code, key, recovery code or password reaches a log entry, a history row or an email.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TwoFactorPrivacyTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-18.9")]
    [Trait("AC", "AC-38.12")]
    public async Task No_log_entry_of_a_set_up_sign_ins_a_move_and_new_codes_holds_a_key_code_recovery_code_or_password()
    {
        var (email, id) = await CreateUserAsync(factory, twoFactor: false);
        using var capture = factory.Logs.Start();
        using var browser = factory.CreateBrowser();

        // Set-up through its pages, then a wrong code, a recovery code, a move and new recovery codes.
        using var login = await OAuthFlow.PostLoginAsync(browser, LoginUrl, email, AccountSecurityTests.Password);
        using var toSetup = await browser.GetAsync(login.Headers.Location);
        var setupHtml = await browser.GetStringAsync(toSetup.Headers.Location);
        var firstKey = SetupKeyIn(setupHtml);
        using var setUp = await SetUpAsync(browser, toSetup.Headers.Location!);
        var recoveryCodes = RecoveryCodesIn(await setUp.Content.ReadAsStringAsync());
        using var other = factory.CreateBrowser();
        using var otherLogin = await OAuthFlow.PostLoginAsync(other, LoginUrl, email, AccountSecurityTests.Password);
        var wrong = WrongCode(await NextCodeAsync(factory, email));
        using var refused = await PostCodeAsync(other, otherLogin.Headers.Location!, wrong);
        using var recovered = await PostRecoveryCodeAsync(other, otherLogin.Headers.Location!, recoveryCodes[0]);
        using var move = await PostFormAsync(browser, MovePath, MovePath, new() { ["Password"] = AccountSecurityTests.Password, ["Code"] = recoveryCodes[1] });
        var moveHtml = await move.Content.ReadAsStringAsync();
        var secondKey = SetupKeyIn(moveHtml);
        var moveCode = CodeForKey(factory, secondKey);
        using var moved = await PostFormAsync(browser, MovePath, $"{MovePath}?handler=Move", HiddenFieldsWith(moveHtml, moveCode));
        using var renewed = await PostFormAsync(browser, CodesPath, CodesPath, new() { ["Password"] = AccountSecurityTests.Password, ["Code"] = recoveryCodes[2] });
        var newCodes = RecoveryCodesIn(await renewed.Content.ReadAsStringAsync());

        var secrets = new List<(string Label, string Value)> { ("password", AccountSecurityTests.Password), ("email", email) };
        foreach (var key in new[] { firstKey, secondKey })
        {
            secrets.Add(("key", key.Replace(" ", string.Empty, StringComparison.Ordinal)));
            secrets.Add(("key in groups", key));
        }

        foreach (var code in recoveryCodes.Concat(newCodes))
        {
            secrets.Add(("recovery code", Plain(code)));
            secrets.Add(("recovery code as shown", code));
        }

        var entries = factory.Logs.Entries.ToList();
        Assert.NotEmpty(entries);
        foreach (var entry in entries)
        {
            foreach (var (label, value) in secrets)
            {
                Assert.False(entry.AllText.Contains(value, StringComparison.Ordinal), $"The {label} appears in a {entry.Level} entry of {entry.Category}: {entry.Message}");
            }

            // A six-digit code is any number, so it is searched for as a whole word only.
            Assert.DoesNotMatch(new Regex($@"\b({Regex.Escape(wrong)}|{Regex.Escape(moveCode)})\b"), entry.AllText);
        }

        // The history names the event and the user, nothing else.
        Assert.Equal(
            [AuditAction.TwoFactorEnabled, AuditAction.RecoveryCodeUsed, AuditAction.RecoveryCodeUsed, AuditAction.TwoFactorMoved, AuditAction.RecoveryCodeUsed, AuditAction.RecoveryCodesRenewed],
            await AuditActionsAsync(factory, id));
    }

    private static Dictionary<string, string> HiddenFieldsWith(string html, string code)
    {
        var fields = HiddenFields(html);
        fields["Code"] = code;
        return fields;
    }
}
