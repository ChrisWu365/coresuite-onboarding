using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.HsDocuments;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.HsPortalKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What the public H&amp;S link shows and serves.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsPortalReadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-05.11a")]
    [Trait("AC", "AC-05.20")]
    public async Task The_link_shows_only_the_employees_own_visible_rows_in_order()
    {
        using var admin = await AdminAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var other = await factory.NewLegacyEmployeeAsync(admin);
        var alpha = await CreateHsOkAsync(admin, $"Alpha {suffix}");
        var beta = await CreateHsOkAsync(admin, $"Beta {suffix}");
        var gamma = await CreateHsOkAsync(admin, $"Gamma {suffix}");
        await AssignHsOkAsync(admin, alpha.Id, employee.Id, other.Id);
        await AssignHsOkAsync(admin, beta.Id, employee.Id);
        await AssignHsOkAsync(admin, gamma.Id, other.Id);
        await factory.AcknowledgeAsync(await factory.AckIdAsync(beta.Id, employee.Id, 1));
        await PublishOkAsync(admin, alpha.Id);
        (await SetActiveAsync(admin, beta.Id, false)).Dispose();
        var token = await LinkTokenAsync(admin, employee.Id);
        using var client = factory.CreateClient();

        var portal = await GetPortalOkAsync(client, token);

        Assert.Equal(employee.FullName.Split(' ')[0], portal.FirstName);
        Assert.True(portal.ExpiresAt > DateTimeOffset.UtcNow.AddDays(6));
        // Alpha v1 is superseded by v2 (hidden, and v2 is not assigned: only the retarget row v2 exists), Gamma is not the employee's.
        Assert.Equal(
            [($"Alpha {suffix}", 2, HsAcknowledgementStatus.Pending), ($"Beta {suffix}", 1, HsAcknowledgementStatus.Acknowledged)],
            portal.Items.Select(item => (item.Title, item.Version, item.Status)).ToList());
        Assert.NotNull(portal.Items[1].AcknowledgedAt);
        Assert.All(portal.Items, item => Assert.NotEqual(Guid.Empty, item.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.11a")]
    public async Task The_item_carries_the_documents_description()
    {
        using var admin = await AdminAsync();
        using var created = await PostHsAsync(admin, Pdf(), $"Described {Guid.NewGuid():N}", "Read before the first shift.");
        var document = await created.Content.ReadFromJsonAsync<CoreSuite.Modules.Hr.Features.HsDocuments.HsDocumentResponse>();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, document!.Id, employee.Id);
        using var client = factory.CreateClient();

        var portal = await GetPortalOkAsync(client, await LinkTokenAsync(admin, employee.Id));

        Assert.Equal("Read before the first shift.", portal.Items.Single().Description);
    }

    [Fact]
    [Trait("AC", "AC-05.11a")]
    public async Task An_employee_without_rows_gets_an_empty_list()
    {
        using var admin = await AdminAsync();
        // An activated worker always has the onboarding H&S rows; only a row from before Slice 17 has none.
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        using var client = factory.CreateClient();

        Assert.Empty((await GetPortalOkAsync(client, await LinkTokenAsync(admin, employee.Id))).Items);
    }

    [Fact]
    [Trait("AC", "AC-05.11a")]
    public async Task Content_is_the_exact_version_of_the_row()
    {
        using var admin = await AdminAsync();
        var version1 = Pdf();
        var version2 = Pdf();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin, pdf: version1);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        await factory.AcknowledgeAsync(await factory.AckIdAsync(document.Id, employee.Id, 1));
        await PublishOkAsync(admin, document.Id, version2);
        var token = await LinkTokenAsync(admin, employee.Id);
        using var client = factory.CreateClient();

        using var v1 = await client.GetAsync($"{ItemUrl(token, await factory.AckIdAsync(document.Id, employee.Id, 1))}/content");
        using var v2 = await client.GetAsync($"{ItemUrl(token, await factory.AckIdAsync(document.Id, employee.Id, 2))}/content");

        Assert.Equal(HttpStatusCode.OK, v1.StatusCode);
        Assert.Equal("application/pdf", v1.Content.Headers.ContentType!.MediaType);
        Assert.Equal(version1, await v1.Content.ReadAsByteArrayAsync());
        Assert.Equal(version2, await v2.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    [Trait("AC", "AC-05.15")]
    [Trait("AC", "AC-05.20")]
    public async Task Content_of_a_superseded_or_foreign_row_is_404()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var other = await factory.NewLegacyEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id, other.Id);
        var supersededId = await factory.AckIdAsync(document.Id, employee.Id, 1);
        var foreignId = await factory.AckIdAsync(document.Id, other.Id, 1);
        await PublishOkAsync(admin, document.Id);
        var token = await LinkTokenAsync(admin, employee.Id);
        using var client = factory.CreateClient();

        using var superseded = await client.GetAsync($"{ItemUrl(token, supersededId)}/content");
        using var foreign = await client.GetAsync($"{ItemUrl(token, foreignId)}/content");
        using var unknown = await client.GetAsync($"{ItemUrl(token, Guid.NewGuid())}/content");

        Assert.Equal(HttpStatusCode.NotFound, superseded.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-05.15")]
    public async Task An_unknown_link_returns_404_on_every_public_endpoint()
    {
        using var client = factory.CreateClient();
        const string token = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        var ackId = Guid.NewGuid();

        using var get = await client.GetAsync(PortalUrl(token));
        using var content = await client.GetAsync($"{ItemUrl(token, ackId)}/content");
        using var acknowledge = await client.PostAsync(ItemUrl(token, ackId), null);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, content.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, acknowledge.StatusCode);
        Assert.Equal("application/problem+json", get.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    [Trait("AC", "AC-05.15")]
    public async Task A_replaced_link_returns_404_and_the_new_one_works()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var oldToken = await LinkTokenAsync(admin, employee.Id);
        var newToken = await LinkTokenAsync(admin, employee.Id);
        using var client = factory.CreateClient();

        using var old = await client.GetAsync(PortalUrl(oldToken));

        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        Assert.Empty((await GetPortalOkAsync(client, newToken)).Items);
    }

    [Fact]
    [Trait("AC", "AC-05.15")]
    public async Task An_expired_link_returns_403_with_reason_expired_on_every_public_endpoint()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        var ackId = await factory.AckIdAsync(document.Id, employee.Id, 1);
        var token = await LinkTokenAsync(admin, employee.Id);
        await factory.ExpireHsLinkAsync(employee.Id);
        using var client = factory.CreateClient();

        using var get = await client.GetAsync(PortalUrl(token));
        using var content = await client.GetAsync($"{ItemUrl(token, ackId)}/content");
        using var acknowledge = await client.PostAsync(ItemUrl(token, ackId), null);

        Assert.Equal("expired", await ForbiddenReasonAsync(get));
        Assert.Equal("expired", await ForbiddenReasonAsync(content));
        Assert.Equal("expired", await ForbiddenReasonAsync(acknowledge));
        Assert.Equal(HsAcknowledgementStatus.Pending, (await factory.AcksOfAsync(document.Id, employee.Id)).Single().Status);
    }
}
