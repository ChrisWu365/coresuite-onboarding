using System.Net;
using static CoreSuite.IntegrationTests.ContractTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Every contract template endpoint is for administrators only, and a refused request changes nothing.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
[Trait("AC", "AC-12.15")]
public class ContractTemplateAuthorizationTests(ApiFactory factory)
{
    private async Task AssertRefusedAsync(HttpClient client, HttpStatusCode expected)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateOkAsync(admin);
        var before = await factory.SnapshotAsync();
        var converted = factory.PdfConverter.Received.Count;

        using var list = await client.GetAsync(Url);
        using var get = await client.GetAsync($"{Url}/{created.Id}");
        using var create = await PostTemplateAsync(client, Docx(), "Refused");
        using var publish = await PublishAsync(client, created.Id, Docx());
        using var active = await SetActiveAsync(client, created.Id, false);
        using var preview = await PreviewAsync(client, Docx());
        using var download = await client.GetAsync($"/api/admin/documents/{Guid.NewGuid()}/content");

        Assert.All(new[] { list, get, create, publish, active, preview, download }, response => Assert.Equal(expected, response.StatusCode));
        Assert.Equal(before, await factory.SnapshotAsync());
        Assert.Equal(converted, factory.PdfConverter.Received.Count);
        var row = await factory.TemplateRowAsync(created.Id);
        Assert.Equal((1, true), (row.CurrentVersion, row.IsActive));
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
