using System.Net;

namespace CoreSuite.IntegrationTests;

/// <summary>The dashboard endpoints are for administrators only.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DashboardAuthorizationTests(ApiFactory factory)
{
    public static TheoryData<string> Urls => [.. DashboardKit.AllUrls];

    [Theory]
    [MemberData(nameof(Urls))]
    [Trait("AC", "AC-06.18")]
    [Trait("AC", "AC-23.12")]
    public async Task An_unauthenticated_request_returns_401(string url)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Urls))]
    [Trait("AC", "AC-06.18")]
    [Trait("AC", "AC-23.12")]
    public async Task A_user_without_the_admin_role_gets_403(string url)
    {
        using var client = await factory.CreateStaffClientAsync();

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
