using System.Net;
using System.Net.Http.Headers;

namespace CoreSuite.IntegrationTests;

/// <summary>The kit's long-lived clients stay signed in past the 15 minutes of one access token (the two-tenant scenario outlives it).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class RenewingBearerHandlerTests(ApiFactory factory)
{
    private async Task<TokenResponse> SignInAgainAsync()
    {
        using var browser = factory.CreateBrowser();
        return await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);
    }

    [Fact]
    public async Task A_token_that_is_due_is_exchanged_for_a_new_one_and_the_request_succeeds()
    {
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);
        var handler = new RenewingBearerHandler(SignInAgainAsync, tokens, TimeSpan.Zero);
        using var client = factory.CreateDefaultClient(handler);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        client.DefaultRequestHeaders.Add(CoreSuite.SharedKernel.TenantAccessAttribute.HeaderName, CoreSuite.SharedKernel.DefaultTenant.Id);

        using var response = await client.GetAsync("/api/admin/sites");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(tokens.AccessToken, handler.CurrentToken);
    }

    [Fact]
    public async Task A_token_that_is_not_the_clients_own_is_never_replaced()
    {
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);
        var handler = new RenewingBearerHandler(SignInAgainAsync, tokens, TimeSpan.Zero);
        using var client = factory.CreateDefaultClient(handler);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");

        using var response = await client.GetAsync("/api/admin/sites");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(tokens.AccessToken, handler.CurrentToken);
    }
}
