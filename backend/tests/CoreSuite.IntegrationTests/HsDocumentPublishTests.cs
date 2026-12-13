using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Publishing new versions and deactivating an H&amp;S document.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsDocumentPublishTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-05.2")]
    public async Task Publishing_makes_the_new_pdf_current_and_the_old_one_stays_downloadable_as_version_1()
    {
        using var admin = await AdminAsync();
        var v1 = Pdf(2000);
        var v2 = Pdf(3000);
        var created = await CreateHsOkAsync(admin, pdf: v1);

        var published = await PublishOkAsync(admin, created.Id, v2);

        Assert.Equal(2, published.CurrentVersion);
        Assert.NotEqual(created.CurrentDocument.Id, published.CurrentDocument.Id);
        var detail = await GetDetailAsync(admin, created.Id);
        Assert.Equal([2, 1], detail.Versions.Select(version => version.Version));
        Assert.Equal(published.CurrentDocument.Id, detail.Versions[0].Document.Id);
        Assert.Equal(created.CurrentDocument.Id, detail.Versions[1].Document.Id);
        Assert.Equal(v2, await admin.GetByteArrayAsync($"/api/admin/documents/{detail.Versions[0].Document.Id}/content"));
        Assert.Equal(v1, await admin.GetByteArrayAsync($"/api/admin/documents/{detail.Versions[1].Document.Id}/content"));
        var audit = await factory.HsAuditAsync(created.Id);
        Assert.Equal(
            [("1", HsDocumentAuditActions.Published), ("2", HsDocumentAuditActions.Published)],
            audit.Select(log => (log.Reason!, log.Action)));
        var row = await factory.HsRowAsync(created.Id);
        Assert.Equal((2, published.CurrentDocument.Id), (row.CurrentVersion, row.CurrentDocumentId));
    }

    [Fact]
    [Trait("AC", "AC-05.3")]
    public async Task A_non_pdf_an_oversized_file_or_no_file_is_400_and_the_version_does_not_change()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var files = factory.StoredFiles();

        using var notPdf = await PublishAsync(admin, created.Id, "just text"u8.ToArray());
        using var oversized = await PublishAsync(admin, created.Id, Pdf((10 * 1024 * 1024) + 1));
        using var noFile = await PublishAsync(admin, created.Id, null);

        await AssertFieldErrorAsync(notPdf, HttpStatusCode.BadRequest, "file", "File must be a PDF or a Word document (.docx).");
        await AssertFieldErrorAsync(oversized, HttpStatusCode.BadRequest, "file", "File must be at most 10 MB.");
        Assert.Equal(HttpStatusCode.BadRequest, noFile.StatusCode);
        Assert.Equal(1, (await factory.HsRowAsync(created.Id)).CurrentVersion);
        Assert.Single(await factory.HsVersionsAsync(created.Id));
        Assert.Equal(files, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-05.19")]
    public async Task Deactivating_refuses_a_new_version_with_409_and_no_stored_file_and_reactivating_allows_it_again()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);

        using var deactivated = await SetActiveAsync(admin, created.Id, false);
        var files = factory.StoredFiles();
        using var refused = await PublishAsync(admin, created.Id, Pdf());

        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.NotNull(await ErrorAsync(refused, "status"));
        var row = await factory.HsRowAsync(created.Id);
        Assert.False(row.IsActive);
        Assert.Equal(1, row.CurrentVersion);
        Assert.Equal(files, factory.StoredFiles());

        using var reactivated = await SetActiveAsync(admin, created.Id, true);
        var published = await PublishOkAsync(admin, created.Id);

        Assert.Equal(HttpStatusCode.OK, reactivated.StatusCode);
        Assert.Equal(2, published.CurrentVersion);
        Assert.Equal(
            [HsDocumentAuditActions.Published, HsDocumentAuditActions.Deactivated, HsDocumentAuditActions.Reactivated, HsDocumentAuditActions.Published],
            (await factory.HsAuditAsync(created.Id)).Select(log => log.Action));
    }

    [Fact]
    [Trait("AC", "AC-05.19")]
    public async Task Setting_the_flag_to_its_current_value_changes_nothing_and_writes_no_audit_row()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);

        using var response = await SetActiveAsync(admin, created.Id, true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(await factory.HsAuditAsync(created.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.19")]
    public async Task Deactivating_keeps_the_versions_and_the_detail_still_reads()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        await PublishOkAsync(admin, created.Id);

        using var response = await SetActiveAsync(admin, created.Id, false);
        var detail = await GetDetailAsync(admin, created.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(detail.Document.IsActive);
        Assert.Equal(2, detail.Document.CurrentVersion);
        Assert.Equal(2, detail.Versions.Count);
    }
}
