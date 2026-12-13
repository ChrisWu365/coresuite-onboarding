using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using static CoreSuite.IntegrationTests.ContractTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Publishing further versions of a template; versions are immutable.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractTemplatePublishTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-12.2")]
    public async Task A_new_version_becomes_the_latest_and_the_earlier_ones_stay_exactly_as_they_were()
    {
        using var admin = await AdminAsync();
        var v1 = Docx("one");
        var created = await CreateOkAsync(admin, docx: v1);
        var firstVersion = Assert.Single(await factory.TemplateVersionsAsync(created.Id));
        var v2 = Docx("two");

        using var response = await PublishAsync(admin, created.Id, v2, "second.docx");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<Modules.Hr.Features.ContractTemplates.ContractTemplateResponse>())!;
        Assert.Equal((created.Id, 2), (body.Id, body.LatestVersion));
        var versions = await factory.TemplateVersionsAsync(created.Id);
        Assert.Equal([1, 2], versions.Select(version => version.Version));
        Assert.Equal(2, (await factory.TemplateRowAsync(created.Id)).CurrentVersion);
        // Version 1: same row, same file, same time.
        Assert.Equal((firstVersion.Id, firstVersion.DocumentId, firstVersion.PublishedAt), (versions[0].Id, versions[0].DocumentId, versions[0].PublishedAt));
        Assert.Equal(v1, await admin.GetByteArrayAsync($"/api/admin/documents/{versions[0].DocumentId}/content"));
        Assert.Equal(v2, await admin.GetByteArrayAsync($"/api/admin/documents/{versions[1].DocumentId}/content"));
        var detail = await GetDetailAsync(admin, created.Id);
        Assert.Equal([(2, true), (1, false)], detail.Versions.Select(version => (version.Version, version.IsLatest)));
        var audit = await factory.TemplateAuditAsync(created.Id);
        Assert.Equal([ContractTemplateAuditActions.Created, ContractTemplateAuditActions.VersionPublished], audit.Select(log => log.Action));
        Assert.Equal("2", audit[1].Reason);
    }

    [Fact]
    [Trait("AC", "AC-12.2")]
    public async Task Three_publishes_in_a_row_count_up_one_by_one()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);

        await PublishOkAsync(admin, created.Id, Docx("a"));
        var third = await PublishOkAsync(admin, created.Id, Docx("b"));

        Assert.Equal(3, third.LatestVersion);
        Assert.Equal([1, 2, 3], (await factory.TemplateVersionsAsync(created.Id)).Select(version => version.Version));
    }

    [Fact]
    [Trait("AC", "AC-12.2")]
    public async Task Publishing_to_an_unknown_template_is_a_404_and_stores_nothing()
    {
        using var admin = await AdminAsync();
        var before = await factory.SnapshotAsync();

        using var response = await PublishAsync(admin, Guid.NewGuid(), Docx());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await factory.SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-12.3")]
    public async Task No_endpoint_changes_or_deletes_a_version_or_a_template()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);
        var versions = await factory.TemplateVersionsAsync(created.Id);
        var before = await factory.SnapshotAsync();

        var responses = new List<HttpResponseMessage>();
        try
        {
            foreach (var path in new[] { $"{Url}/{created.Id}", $"{Url}/{created.Id}/versions", $"{Url}/{created.Id}/versions/1", $"{Url}/{created.Id}/versions/{versions[0].Id}" })
            {
                responses.Add(await admin.DeleteAsync(path));
                responses.Add(await admin.PutAsync(path, new StringContent("{}", System.Text.Encoding.UTF8, "application/json")));
                responses.Add(await admin.PatchAsync(path, new StringContent("{}", System.Text.Encoding.UTF8, "application/json")));
            }

            Assert.All(responses, response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed }));
        }
        finally
        {
            responses.ForEach(response => response.Dispose());
        }

        Assert.Equal(before, await factory.SnapshotAsync());
        Assert.Equal(versions.Select(version => (version.Id, version.DocumentId, version.PublishedAt)), (await factory.TemplateVersionsAsync(created.Id)).Select(version => (version.Id, version.DocumentId, version.PublishedAt)));
    }

    [Fact]
    [Trait("AC", "AC-12.3")]
    public async Task The_document_of_a_published_version_cannot_be_removed_from_under_it()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);
        var version = Assert.Single(await factory.TemplateVersionsAsync(created.Id));

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => factory.QueryAsync(db =>
            Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlAsync(
                db.Database, $"DELETE FROM hr.documents WHERE id = {version.DocumentId}")));

        var postgres = Assert.IsType<Npgsql.PostgresException>(exception is Npgsql.PostgresException ? exception : exception.InnerException);
        Assert.Equal(Npgsql.PostgresErrorCodes.ForeignKeyViolation, postgres.SqlState);
    }
}
