using CoreSuite.Modules.Identity.Security;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Making new recovery codes (slice 32).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TwoFactorCodesTests(ApiFactory factory)
{
    private const string Password = AccountSecurityTests.Password;

    [Fact]
    [Trait("AC", "AC-38.6")]
    [Trait("AC", "AC-38.9")]
    [Trait("AC", "AC-38.11")]
    public async Task New_recovery_codes_need_the_password_and_a_code_are_shown_once_and_end_the_old_ones()
    {
        var (email, id, oldCodes, browser, _) = await SignedInMemberAsync(factory);
        using var session = browser;
        using var refused = await ConfirmAsync(browser, CodesPath, "Wrong-Password1!", await NextCodeAsync(factory, email));
        Assert.Contains(ConfirmFailedText, await refused.Content.ReadAsStringAsync());
        Assert.Empty(await AuditActionsAsync(factory, id));

        using var renewed = await ConfirmAsync(browser, CodesPath, Password, await NextCodeAsync(factory, email));

        var html = await renewed.Content.ReadAsStringAsync();
        Assert.Contains("Your new recovery codes", html);
        var newCodes = RecoveryCodesIn(html);
        Assert.Equal(10, newCodes.Count);
        Assert.Empty(newCodes.Select(Plain).Intersect(oldCodes));
        Assert.Equal([AuditAction.RecoveryCodesRenewed], await AuditActionsAsync(factory, id));
        using var other = factory.CreateBrowser();
        using var login = await OAuthFlow.PostLoginAsync(other, LoginUrl, email, Password);
        using var old = await PostRecoveryCodeAsync(other, login.Headers.Location!, oldCodes[0]);
        Assert.Contains(WrongCodeText, await old.Content.ReadAsStringAsync());
        using var fresh = await PostRecoveryCodeAsync(other, login.Headers.Location!, newCodes[0]);
        Assert.Contains("You have 9 recovery codes left", await fresh.Content.ReadAsStringAsync());
    }
}
