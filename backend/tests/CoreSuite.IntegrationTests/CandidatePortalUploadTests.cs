using System.Net;
using System.Net.Http.Json;
using System.Text;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.UploadCandidateDocument;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What a candidate may upload through the link, and what happens to the file and its row.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidatePortalUploadTests(ApiFactory factory)
{
    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    private async Task AssertRejectedAsync(HttpResponseMessage response, Guid candidateId, List<string> filesBefore, string field, string message)
    {
        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, field, message);
        Assert.Empty(await factory.DocumentsOfAsync(candidateId));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(candidateId));
    }

    [Fact]
    public async Task Upload_stores_the_document_and_returns_201_with_its_metadata()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var pdf = Pdf();

        using var response = await PostUploadAsync(client, token, pdf, DocumentTypeIds.Qualifications, @"C:\Users\jane\Trade Certificate.PDF");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<DocumentResponse>())!;
        var row = Assert.Single(await factory.DocumentsOfAsync(id));
        Assert.Equal(row.Id, body.Id);
        Assert.Equal(DocumentTypeIds.Qualifications, body.DocumentTypeId);
        Assert.Equal("Qualifications", body.DocumentTypeCode);
        // Only the file name is kept, not the path the browser sent with it.
        Assert.Equal("Trade Certificate.PDF", body.OriginalFileName);
        Assert.Equal(pdf.Length, body.SizeBytes);
        Assert.Equal(body.CreatedAt, body.UpdatedAt);
        Assert.Equal("application/pdf", row.ContentType);
        Assert.Equal(pdf.Length, row.SizeBytes);
        Assert.Null(row.EmployeeId);
        // Public endpoints have no signed-in user: the audit columns stay empty and the audit log names the candidate.
        Assert.Null(row.CreatedBy);
        var log = Assert.Single(await factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(entry => entry.EntityId == id && entry.Action == CandidateAuditActions.DocumentUploaded).ToListAsync()));
        Assert.Equal(AuditLog.CandidateActor, log.Actor);
        Assert.Null(log.FromStatus);
        Assert.Null(log.ToStatus);
        Assert.Equal("Qualifications", log.Reason);
    }

    [Fact]
    public async Task The_stored_file_is_not_the_plain_pdf()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var pdf = Pdf();

        await UploadAsync(client, token, pdf, DocumentTypeIds.IdDocs);

        var row = Assert.Single(await factory.DocumentsOfAsync(id));
        var onDisk = await File.ReadAllBytesAsync(factory.StoredPath(row.StorageKey));
        Assert.NotEqual(pdf, onDisk);
        // 12-byte nonce + ciphertext + 16-byte tag; neither the PDF signature nor its text can be read.
        Assert.Equal(12 + pdf.Length + 16, onDisk.Length);
        var text = Encoding.Latin1.GetString(onDisk);
        Assert.DoesNotContain("%PDF-", text);
        Assert.DoesNotContain(PdfMarker, text);
    }

    [Theory]
    [InlineData("passport.pdf", "application/pdf", "<html>not a pdf</html>")]
    [InlineData("passport.pdf", "application/pdf", "PDF-1.7 without the percent sign")]
    [InlineData("passport.pdf", "application/pdf", "%PD")]
    [InlineData("passport.exe", "application/pdf", "%PDF-1.7 real signature, wrong extension")]
    [InlineData("passport.pdf.png", "application/pdf", "%PDF-1.7 real signature, wrong extension")]
    [InlineData("passport.pdf", "image/png", "%PDF-1.7 real signature, wrong content type")]
    public async Task A_file_that_is_not_a_pdf_in_name_type_and_content_returns_400(string fileName, string contentType, string content)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        using var response = await PostUploadAsync(client, token, Encoding.ASCII.GetBytes(content), DocumentTypeIds.IdDocs, fileName, contentType);

        await AssertRejectedAsync(response, id, filesBefore, "file", "File must be a PDF.");
    }

    [Fact]
    public async Task A_missing_or_empty_file_returns_400()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();
        using var withoutFile = new MultipartFormDataContent { { new StringContent("2"), "documentTypeId" } };

        using var missing = await client.PostAsync($"{PortalUrl}/{token}/documents", withoutFile);
        using var empty = await PostUploadAsync(client, token, [], DocumentTypeIds.IdDocs);

        await AssertRejectedAsync(missing, id, filesBefore, "file", "File is required.");
        await AssertRejectedAsync(empty, id, filesBefore, "file", "File is empty.");
    }

    [Fact]
    public async Task A_file_over_10_MB_is_refused_and_one_of_exactly_10_MB_is_accepted()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();
        const int limit = 10 * 1024 * 1024;

        using var tooLarge = await PostUploadAsync(client, token, Pdf(limit + 1), DocumentTypeIds.IdDocs);
        using var farTooLarge = await PostUploadAsync(client, token, Pdf(limit + (1024 * 1024)), DocumentTypeIds.IdDocs);

        await AssertRejectedAsync(tooLarge, id, filesBefore, "file", "File must be at most 10 MB.");
        // Beyond the request limit the body is refused before the file is even read.
        Assert.Contains(farTooLarge.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.RequestEntityTooLarge });
        Assert.Empty(await factory.DocumentsOfAsync(id));
        Assert.Equal(filesBefore, factory.StoredFiles());

        var atLimit = await UploadAsync(client, token, Pdf(limit), DocumentTypeIds.IdDocs);
        Assert.Equal(limit, atLimit.SizeBytes);
    }

    [Theory]
    [InlineData(DocumentTypeIds.EmploymentContracts)]
    [InlineData(DocumentTypeIds.SignedContracts)]
    [InlineData(DocumentTypeIds.HsDocs)]
    [InlineData((short)0)]
    [InlineData((short)99)]
    public async Task A_document_type_a_candidate_may_not_use_returns_400(short documentTypeId)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        using var response = await PostUploadAsync(client, token, Pdf(), documentTypeId);

        await AssertRejectedAsync(response, id, filesBefore, "documentTypeId", "This document type cannot be uploaded by a candidate.");
    }

    [Fact]
    public async Task A_missing_document_type_returns_400()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        using var response = await PostUploadAsync(client, token, Pdf(), documentTypeId: null);

        await AssertRejectedAsync(response, id, filesBefore, "documentTypeId", "Document type is required.");
    }

    [Theory]
    [InlineData(DocumentTypeIds.CandidateDocs, "CandidateDocs")]
    [InlineData(DocumentTypeIds.IdDocs, "IdDocs")]
    [InlineData(DocumentTypeIds.Qualifications, "Qualifications")]
    [InlineData(DocumentTypeIds.Other, "Other")]
    public async Task Each_candidate_document_type_is_accepted(short documentTypeId, string code)
    {
        var (_, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        var document = await UploadAsync(client, token, Pdf(), documentTypeId);

        Assert.Equal(code, document.DocumentTypeCode);
    }

    [Fact]
    public async Task Uploading_the_same_type_again_replaces_the_row_and_removes_the_old_file()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var first = await UploadAsync(client, token, Pdf(2000), DocumentTypeIds.IdDocs, "first.pdf");
        var other = await UploadAsync(client, token, Pdf(), DocumentTypeIds.Other, "other.pdf");
        var firstRow = (await factory.DocumentsOfAsync(id)).Single(row => row.Id == first.Id);
        var filesBefore = factory.StoredFiles();

        var second = await UploadAsync(client, token, Pdf(3000), DocumentTypeIds.IdDocs, "second.pdf");

        // Still one row per type, and it is the same row pointing at the new file.
        var rows = await factory.DocumentsOfAsync(id);
        Assert.Equal(2, rows.Count);
        var replaced = rows.Single(row => row.DocumentTypeId == DocumentTypeIds.IdDocs);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.Id, replaced.Id);
        Assert.Equal("second.pdf", replaced.OriginalFileName);
        Assert.Equal(3000, replaced.SizeBytes);
        Assert.NotEqual(firstRow.StorageKey, replaced.StorageKey);
        Assert.Equal(firstRow.CreatedAt, replaced.CreatedAt);
        Assert.True(replaced.UpdatedAt > firstRow.UpdatedAt);
        Assert.False(File.Exists(factory.StoredPath(firstRow.StorageKey)));
        Assert.True(File.Exists(factory.StoredPath(replaced.StorageKey)));
        Assert.Equal(filesBefore.Count, factory.StoredFiles().Count);
        Assert.Equal(other.Id, rows.Single(row => row.DocumentTypeId == DocumentTypeIds.Other).Id);
        Assert.Equal(
            [
                CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded,
                CandidateAuditActions.DocumentUploaded, CandidateAuditActions.DocumentReplaced,
            ],
            await factory.AuditActionsAsync(id));
    }

    [Fact]
    public async Task A_failed_database_save_leaves_no_file_behind()
    {
        var (id, token) = await NewCandidateAsync();
        var pdf = Pdf();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        var handler = scope.ServiceProvider.GetRequiredService<UploadCandidateDocumentHandler>();
        // A pending row that the database will refuse (unknown document type) makes the handler's save fail
        // after it has already stored the file.
        db.Documents.Add(DocumentStorageTests.NewDocument(LocalFileStorageService.GenerateKey(DateTimeOffset.UtcNow), documentTypeId: 99));
        var filesBefore = factory.StoredFiles();
        using var content = new MemoryStream(pdf);
        var file = new FormFile(content, 0, pdf.Length, "file", "passport.pdf") { Headers = new HeaderDictionary(), ContentType = "application/pdf" };
        var request = new UploadCandidateDocumentRequest { File = file, DocumentTypeId = DocumentTypeIds.IdDocs };

        await Assert.ThrowsAsync<DbUpdateException>(() => handler.HandleAsync(token, request, CancellationToken.None));

        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Empty(await factory.DocumentsOfAsync(id));
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }
}
