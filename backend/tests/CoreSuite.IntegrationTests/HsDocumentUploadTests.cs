using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An administrator uploading version 1 of an H&amp;S document, reading the list and the detail.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsDocumentUploadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-05.1")]
    public async Task A_valid_upload_creates_an_active_version_1_with_an_unowned_hs_document_and_an_audit_row()
    {
        using var admin = await AdminAsync();
        var pdf = Pdf();

        using var response = await PostHsAsync(admin, pdf, "  Fire safety  ", "  Evacuation routes  ", false, @"C:\hs\Fire safety.PDF");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
        Assert.Equal("Fire safety", body.Title);
        Assert.Equal("Evacuation routes", body.Description);
        Assert.False(body.IsMandatory);
        Assert.True(body.IsActive);
        Assert.Equal(1, body.CurrentVersion);
        Assert.Equal(DocumentTypeIds.HsDocs, body.CurrentDocument.DocumentTypeId);
        Assert.Equal("HsDocs", body.CurrentDocument.DocumentTypeCode);
        Assert.Equal("Fire safety.PDF", body.CurrentDocument.OriginalFileName);
        Assert.Equal(pdf.Length, body.CurrentDocument.SizeBytes);

        var row = await factory.HsRowAsync(body.Id);
        Assert.Equal(body.CurrentDocument.Id, row.CurrentDocumentId);
        var version = Assert.Single(await factory.HsVersionsAsync(body.Id));
        Assert.Equal((1, row.CurrentDocumentId), (version.Version, version.DocumentId));
        var document = await factory.QueryAsync(db => db.Documents.FindAsync(row.CurrentDocumentId).AsTask());
        Assert.Null(document!.CandidateId);
        Assert.Null(document.EmployeeId);
        var audit = Assert.Single(await factory.HsAuditAsync(body.Id));
        Assert.Equal((HsDocumentAuditActions.Published, "1"), (audit.Action, audit.Reason));
        Assert.Equal(pdf, await admin.GetByteArrayAsync($"/api/admin/documents/{body.CurrentDocument.Id}/content"));
    }

    [Fact]
    [Trait("AC", "AC-05.1")]
    public async Task A_missing_description_is_stored_as_none()
    {
        using var admin = await AdminAsync();

        using var response = await PostHsAsync(admin, Pdf());

        var body = (await response.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
        Assert.Null(body.Description);
    }

    [Fact]
    [Trait("AC", "AC-05.3")]
    public async Task A_title_of_201_characters_or_a_description_of_2001_is_refused()
    {
        using var admin = await AdminAsync();
        var before = await factory.HsDocumentCountAsync();

        using var longTitle = await PostHsAsync(admin, Pdf(), new string('a', 201));
        using var longDescription = await PostHsAsync(admin, Pdf(), "Fire safety", new string('a', 2001));

        await AssertFieldErrorAsync(longTitle, HttpStatusCode.BadRequest, "title", "Title must be at most 200 characters.");
        await AssertFieldErrorAsync(longDescription, HttpStatusCode.BadRequest, "description", "Description must be at most 2000 characters.");
        Assert.Equal(before, await factory.HsDocumentCountAsync());
    }

    [Fact]
    [Trait("AC", "AC-05.3")]
    public async Task A_blank_title_a_missing_flag_a_non_pdf_and_an_oversized_file_are_refused_and_store_nothing()
    {
        using var admin = await AdminAsync();
        var before = await factory.HsDocumentCountAsync();
        var files = factory.StoredFiles();

        using var blank = await PostHsAsync(admin, Pdf(), "   ");
        using var noFlag = await PostHsAsync(admin, Pdf(), isMandatory: null);
        using var notPdf = await PostHsAsync(admin, "just text"u8.ToArray(), fileName: "notes.pdf");
        using var wrongType = await PostHsAsync(admin, Pdf(), fileName: "notes.txt", contentType: "text/plain");
        using var oversized = await PostHsAsync(admin, Pdf((10 * 1024 * 1024) + 1));
        using var noFile = await PostHsAsync(admin, null);

        await AssertFieldErrorAsync(blank, HttpStatusCode.BadRequest, "title", "Title is required.");
        await AssertFieldErrorAsync(noFlag, HttpStatusCode.BadRequest, "isMandatory", "IsMandatory is required.");
        await AssertFieldErrorAsync(notPdf, HttpStatusCode.BadRequest, "file", "File must be a PDF or a Word document (.docx).");
        await AssertFieldErrorAsync(wrongType, HttpStatusCode.BadRequest, "file", "File must be a PDF or a Word document (.docx).");
        await AssertFieldErrorAsync(oversized, HttpStatusCode.BadRequest, "file", "File must be at most 10 MB.");
        await AssertFieldErrorAsync(noFile, HttpStatusCode.BadRequest, "file", "File is required.");
        Assert.Equal(before, await factory.HsDocumentCountAsync());
        Assert.Equal(files, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-05.1")]
    public async Task The_list_shows_the_new_document_first_and_the_detail_its_one_version()
    {
        using var admin = await AdminAsync();
        await CreateHsOkAsync(admin, "Older");
        var created = await CreateHsOkAsync(admin, "Newest");

        var list = (await admin.GetFromJsonAsync<List<HsDocumentResponse>>(Url))!;
        var detail = await GetDetailAsync(admin, created.Id);

        Assert.Equal(created.Id, list[0].Id);
        Assert.Equal(created.CurrentDocument.Id, list[0].CurrentDocument.Id);
        Assert.Equal(created.Id, detail.Document.Id);
        var version = Assert.Single(detail.Versions);
        Assert.Equal((1, created.CurrentDocument.Id), (version.Version, version.Document.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.1")]
    public async Task An_unknown_document_id_is_404_on_every_route()
    {
        using var admin = await AdminAsync();
        var id = Guid.NewGuid();
        var files = factory.StoredFiles();

        using var get = await admin.GetAsync($"{Url}/{id}");
        using var publish = await PublishAsync(admin, id, Pdf());
        using var active = await SetActiveAsync(admin, id, false);

        Assert.All([get, publish, active], response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        // The lookup happens before any storage write: a 404 publish leaves no file behind.
        Assert.Equal(files, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-05.19")]
    public async Task Setting_active_without_the_flag_is_400()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);

        using var response = await admin.PostAsJsonAsync($"{Url}/{created.Id}/active", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await factory.HsRowAsync(created.Id)).IsActive);
    }
}
