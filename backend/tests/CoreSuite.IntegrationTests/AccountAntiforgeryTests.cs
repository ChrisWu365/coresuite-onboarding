using System.Net;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Every account page that takes a POST refuses one without its antiforgery token (slice 32).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class AccountAntiforgeryTests(ApiFactory factory)
{
    [Theory]
    [Trait("AC", "AC-32.13")]
    [Trait("AC", "AC-33.14")]
    [InlineData("/account/login")]
    [InlineData(TwoFactorPath)]
    [InlineData(SetupPath)]
    [InlineData("/account/forgot-password")]
    [InlineData("/account/reset-password")]
    [InlineData("/account/change-password")]
    [InlineData(MovePath)]
    [InlineData(MovePath + "?handler=Move")]
    [InlineData(CodesPath)]
    [InlineData("/account/invitation?token=unknown")]
    [InlineData("/account/invitation?token=unknown&handler=accept")]
    [InlineData("/account/invitation?token=unknown&handler=signout")]
    public async Task A_post_without_the_antiforgery_token_is_refused_with_400(string path)
    {
        // Signed in, so that the pages which need a sign-in get as far as the token check.
        var (_, _, _, browser, _) = await SignedInMemberAsync(factory);
        using var session = browser;

        using var response = await browser.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = "someone@coresuite.test",
            ["Password"] = AccountSecurityTests.Password,
            ["Code"] = "123456",
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
