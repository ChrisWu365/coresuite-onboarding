using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Administrators read documents back through the API, decrypted; nobody reads them any other way.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class DocumentDownloadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Admin_download_returns_the_uploaded_bytes_with_the_stored_type_and_file_name()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var anonymous = factory.CreateClient();
        var pdf = Pdf(300_000);
        var document = await UploadAsync(anonymous, TokenOf(created), pdf, DocumentTypeIds.IdDocs, "Jane passport.pdf");

        using var response = await admin.GetAsync($"{DocumentsUrl}/{document.Id}/content");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(pdf, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        var disposition = response.Content.Headers.ContentDisposition!;
        Assert.Equal("attachment", disposition.DispositionType);
        Assert.Equal("Jane passport.pdf", disposition.FileNameStar ?? disposition.FileName!.Trim('"'));
    }

    [Fact]
    public async Task After_a_replacement_the_download_returns_the_new_file()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var anonymous = factory.CreateClient();
        var document = await UploadAsync(anonymous, TokenOf(created), Pdf(), DocumentTypeIds.IdDocs);
        var replacement = Pdf(5000);
        await UploadAsync(anonymous, TokenOf(created), replacement, DocumentTypeIds.IdDocs);

        var downloaded = await admin.GetByteArrayAsync($"{DocumentsUrl}/{document.Id}/content");

        Assert.Equal(replacement, downloaded);
    }

    [Fact]
    public async Task The_document_stays_downloadable_after_the_candidate_has_submitted()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var anonymous = factory.CreateClient();
        var pdf = Pdf();
        var document = await UploadAsync(anonymous, TokenOf(created), pdf, DocumentTypeIds.Other);
        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.PendingReview);

        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{created.Candidate.Id}"))!;
        var downloaded = await admin.GetByteArrayAsync($"{DocumentsUrl}/{Assert.Single(detail.Documents).Id}/content");

        Assert.Equal(CandidateStatus.PendingReview, detail.Status);
        Assert.Equal(document.Id, detail.Documents[0].Id);
        Assert.Equal(pdf, downloaded);
    }

    [Fact]
    public async Task Unknown_document_returns_404_problem_details()
    {
        using var admin = await AdminAsync();

        using var unknown = await admin.GetAsync($"{DocumentsUrl}/{Guid.NewGuid()}/content");
        using var notAGuid = await admin.GetAsync($"{DocumentsUrl}/not-a-guid/content");

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var problem = JsonDocument.Parse(await unknown.Content.ReadAsStringAsync());
        Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Document not found.", problem.RootElement.GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.NotFound, notAGuid.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-01.37")]
    public async Task A_document_whose_file_is_missing_from_storage_returns_404()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var anonymous = factory.CreateClient();
        var document = await UploadAsync(anonymous, TokenOf(created), Pdf(), DocumentTypeIds.IdDocs);
        var row = Assert.Single(await factory.DocumentsOfAsync(created.Candidate.Id));
        File.Delete(factory.StoredPath(row.StorageKey));

        using var response = await admin.GetAsync($"{DocumentsUrl}/{document.Id}/content");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }
}
