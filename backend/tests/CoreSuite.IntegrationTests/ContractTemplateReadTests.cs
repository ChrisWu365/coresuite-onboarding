using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.ContractTemplates;
using CoreSuite.Modules.Hr.Features.ContractTemplates.ListContractTemplates;
using static CoreSuite.IntegrationTests.ContractTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The template list and detail, and the 404s of every template-addressed endpoint.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractTemplateReadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static async Task<List<ContractTemplateResponse>> ListAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<ContractTemplateResponse>>())!;
    }

    [Fact]
    [Trait("AC", "AC-12.11")]
    public async Task The_list_shows_title_latest_version_its_publish_date_and_state_with_the_last_change_first()
    {
        using var admin = await AdminAsync();
        var older = await CreateOkAsync(admin);
        var newer = await CreateOkAsync(admin);
        await PublishOkAsync(admin, older.Id);

        var list = await ListAsync(admin);

        var indexOlder = list.FindIndex(item => item.Id == older.Id);
        var indexNewer = list.FindIndex(item => item.Id == newer.Id);
        Assert.True(indexOlder >= 0 && indexNewer >= 0);
        Assert.True(indexOlder < indexNewer, "The template that changed last must come first.");
        var item = list[indexOlder];
        var versions = await factory.TemplateVersionsAsync(older.Id);
        Assert.Equal((older.Title, true, 2), (item.Title, item.IsActive, item.LatestVersion));
        Assert.Equal(versions[1].PublishedAt, item.LatestPublishedAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    [Trait("AC", "AC-12.11")]
    public async Task A_deactivated_template_stays_listed_and_moves_to_the_top()
    {
        using var admin = await AdminAsync();
        var first = await CreateOkAsync(admin);
        await CreateOkAsync(admin);

        using var _ = await SetActiveAsync(admin, first.Id, false);

        var list = await ListAsync(admin);
        Assert.Equal((first.Id, false), (list[0].Id, list[0].IsActive));
    }

    [Fact]
    [Trait("AC", "AC-12.11")]
    public async Task With_no_templates_the_list_is_empty()
    {
        var list = await factory.InEmptyDatabaseAsync(db => new ListContractTemplatesHandler(db).HandleAsync(CancellationToken.None));

        Assert.Empty(list);
    }

    [Fact]
    [Trait("AC", "AC-12.12")]
    public async Task The_detail_lists_versions_newest_first_with_file_publisher_and_a_downloadable_original()
    {
        using var admin = await AdminAsync();
        var v1 = Docx("one");
        var v2 = Docx("two");
        var created = await CreateOkAsync(admin, docx: v1);
        using (var response = await PublishAsync(admin, created.Id, v2, "Second draft.docx"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var detail = await GetDetailAsync(admin, created.Id);

        Assert.Equal((created.Id, created.Title, 2), (detail.Template.Id, detail.Template.Title, detail.Template.LatestVersion));
        Assert.Equal([2, 1], detail.Versions.Select(version => version.Version));
        Assert.Equal(["Second draft.docx", "agreement.docx"], detail.Versions.Select(version => version.FileName));
        Assert.All(detail.Versions, version => Assert.Equal(ApiFactory.AdminEmail, version.PublishedBy, ignoreCase: true));
        Assert.Equal([true, false], detail.Versions.Select(version => version.IsLatest));
        Assert.Equal(v2, await admin.GetByteArrayAsync($"/api/admin/documents/{detail.Versions[0].DocumentId}/content"));
        Assert.Equal(v1, await admin.GetByteArrayAsync($"/api/admin/documents/{detail.Versions[1].DocumentId}/content"));
        var stored = await factory.TemplateVersionsAsync(created.Id);
        Assert.Equal(stored[1].PublishedAt, detail.Versions[0].PublishedAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    [Trait("AC", "AC-12.16")]
    public async Task An_unknown_template_id_is_a_404_for_detail_new_version_activation_and_download()
    {
        using var admin = await AdminAsync();
        var unknown = Guid.NewGuid();

        using var detail = await admin.GetAsync($"{Url}/{unknown}");
        using var publish = await PublishAsync(admin, unknown, Docx());
        using var active = await SetActiveAsync(admin, unknown, false);
        using var download = await admin.GetAsync($"/api/admin/documents/{unknown}/content");

        Assert.All(new[] { detail, publish, active, download }, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }
}
