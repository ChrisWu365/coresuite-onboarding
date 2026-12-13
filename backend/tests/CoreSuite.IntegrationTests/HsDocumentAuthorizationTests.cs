using System.Net;
using System.Net.Http.Json;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The H&amp;S document endpoints are for administrators only, and a refused request changes nothing.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-05.16")]
[Trait("AC", "AC-15.13")]
public class HsDocumentAuthorizationTests(ApiFactory factory)
{
    private async Task AssertRefusedAsync(HttpClient client, HttpStatusCode expected)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateHsOkAsync(admin);
        var count = await factory.HsDocumentCountAsync();
        var files = factory.StoredFiles();

        using var list = await client.GetAsync(Url);
        using var get = await client.GetAsync($"{Url}/{created.Id}");
        using var create = await PostHsAsync(client, Pdf());
        using var publish = await PublishAsync(client, created.Id, Pdf());
        using var active = await client.PostAsJsonAsync($"{Url}/{created.Id}/active", new { isActive = false });
        using var assign = await AssignHsAsync(client, created.Id, new { all = true });

        Assert.All(
            new[] { list, get, create, publish, active, assign }, response => Assert.Equal(expected, response.StatusCode));
        Assert.Equal(count, await factory.HsDocumentCountAsync());
        Assert.Equal(files, factory.StoredFiles());
        var row = await factory.HsRowAsync(created.Id);
        Assert.Equal((1, true), (row.CurrentVersion, row.IsActive));
        Assert.Single(await factory.HsAuditAsync(created.Id));
        Assert.Empty(await factory.AcksOfDocumentAsync(created.Id));
    }

    [Fact]
    public async Task Unauthenticated_requests_return_401()
    {
        using var client = factory.CreateClient();

        await AssertRefusedAsync(client, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_user_without_the_admin_role_gets_403()
    {
        using var client = await factory.CreateStaffClientAsync();

        await AssertRefusedAsync(client, HttpStatusCode.Forbidden);
    }
}
