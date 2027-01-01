using System.Net;
using System.Net.Http.Json;
using System.Text;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An administrator uploading a document for a candidate, from submission until conversion.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateAdminUploadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task AssertNothingStoredAsync(Guid candidateId, List<string> filesBefore)
    {
        Assert.Empty(await factory.DocumentsOfAsync(candidateId));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(candidateId));
    }

    [Theory]
    [InlineData(DocumentTypeIds.CandidateDocs, "CandidateDocs")]
    [InlineData(DocumentTypeIds.IdDocs, "IdDocs")]
    [InlineData(DocumentTypeIds.EmploymentContracts, "EmploymentContracts")]
    [InlineData(DocumentTypeIds.SignedContracts, "SignedContracts")]
    [InlineData(DocumentTypeIds.HsDocs, "HsDocs")]
    [InlineData(DocumentTypeIds.Qualifications, "Qualifications")]
    [InlineData(DocumentTypeIds.Other, "Other")]
    public async Task Every_document_type_is_accepted_and_audited_with_the_admin_as_actor(short typeId, string code)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        var pdf = Pdf();

        using var response = await PostAdminUploadAsync(admin, id, pdf, typeId, @"C:\hr\Signed Contract.PDF");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<DocumentResponse>())!;
        var row = Assert.Single(await factory.DocumentsOfAsync(id));
        Assert.Equal(row.Id, body.Id);
        Assert.Equal(typeId, body.DocumentTypeId);
        Assert.Equal(code, body.DocumentTypeCode);
        Assert.Equal("Signed Contract.PDF", body.OriginalFileName);
        Assert.Equal(pdf.Length, body.SizeBytes);
        Assert.Equal("application/pdf", row.ContentType);
        Assert.Null(row.EmployeeId);

        // Stored encrypted, and served back byte for byte by the admin download.
        var onDisk = await File.ReadAllBytesAsync(factory.StoredPath(row.StorageKey));
        Assert.DoesNotContain(PdfMarker, Encoding.Latin1.GetString(onDisk));
        Assert.Equal(pdf, await admin.GetByteArrayAsync($"{DocumentsUrl}/{body.Id}/content"));

        // The row and the audit entry name the administrator, and the entry says which type was uploaded.
        var candidate = await factory.CandidateAsync(id);
        Assert.Equal(candidate.CreatedBy, row.CreatedBy);
        var logs = await factory.AuditLogsAsync(id);
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded], logs.Select(log => log.Action));
        Assert.True(Guid.TryParse(logs[1].Actor, out _));
        Assert.Equal(candidate.CreatedBy, logs[1].Actor);
        Assert.Equal(code, logs[1].Reason);
        Assert.Null(logs[1].FromStatus);
        Assert.Null(logs[1].ToStatus);
        Assert.Equal(CandidateStatus.PendingReview, candidate.Status);
    }

    [Theory]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ReadyForActivation)]
    [InlineData(CandidateStatus.Closed)]
    public async Task Upload_is_allowed_in_every_status_after_submission(CandidateStatus status)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, status);

        using var response = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.HsDocs);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(await factory.DocumentsOfAsync(id));
        Assert.Equal(status, (await factory.CandidateAsync(id)).Status);
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        Assert.Equal("HsDocs", Assert.Single(detail.Documents).DocumentTypeCode);
    }

    [Theory]
    [InlineData(CandidateStatus.Invited)]
    public async Task Upload_while_the_candidate_is_still_editing_returns_409(CandidateStatus status)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, status);
        var filesBefore = factory.StoredFiles();

        using var response = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.EmploymentContracts);

        await AssertFieldErrorAsync(
            response, HttpStatusCode.Conflict, "status", $"Documents can be added only after the candidate has submitted; the status is \"{TransitionRefusal.InWords(status)}\".");
        await AssertNothingStoredAsync(id, filesBefore);
    }

    [Fact]
    public async Task Upload_for_an_activated_candidate_returns_409()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        await ActivateOkAsync(admin, id);
        var filesBefore = factory.StoredFiles();

        using var response = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.SignedContracts);

        await AssertFieldErrorAsync(
            response, HttpStatusCode.Conflict, "status", "The candidate has been converted to an employee; documents can no longer be added here.");
        // Nothing but the activation itself is on record: no document row, no file, no upload entry.
        Assert.Empty(await factory.DocumentsOfAsync(id));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.Activated], await factory.AuditActionsAsync(id));
    }

    [Fact]
    public async Task Uploading_a_type_again_replaces_the_document_and_removes_the_old_file()
    {
        using var admin = await AdminAsync();
        using var anonymous = factory.CreateClient();
        var created = await CreateAsync(admin);
        var id = created.Candidate.Id;
        // The candidate's own upload is replaced as well: there is one document per type, whoever uploaded it.
        var byCandidate = await UploadAsync(anonymous, TokenOf(created), Pdf(), DocumentTypeIds.IdDocs, "by-candidate.pdf");
        // The candidate finishes the wizard (its proof of the right to work is a second document) and submits over HTTP.
        await CompleteWizardAsync(anonymous, TokenOf(created));
        using var submitted = await PostSubmitAsync(anonymous, TokenOf(created));
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var proof = DocumentOfType(await factory.DocumentsOfAsync(id), DocumentTypeIds.RightToWork);
        var candidateKey = DocumentOfType(await factory.DocumentsOfAsync(id), DocumentTypeIds.IdDocs).StorageKey;

        using var first = await PostAdminUploadAsync(admin, id, Pdf(2000), DocumentTypeIds.IdDocs, "first.pdf");
        var firstKey = DocumentOfType(await factory.DocumentsOfAsync(id), DocumentTypeIds.IdDocs).StorageKey;
        var second = Pdf(3000);
        using var replaced = await PostAdminUploadAsync(admin, id, second, DocumentTypeIds.IdDocs, "second.pdf");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, replaced.StatusCode);
        var body = (await replaced.Content.ReadFromJsonAsync<DocumentResponse>())!;
        var documents = await factory.DocumentsOfAsync(id);
        var row = DocumentOfType(documents, DocumentTypeIds.IdDocs);
        // The proof, the identity document, and the agreement generated at the submission.
        Assert.Equal(3, documents.Count);
        Assert.Equal(proof.Id, DocumentOfType(documents, DocumentTypeIds.RightToWork).Id);
        Assert.Equal(byCandidate.Id, body.Id);
        Assert.Equal(byCandidate.Id, row.Id);
        Assert.Equal("second.pdf", row.OriginalFileName);
        Assert.Equal(second.Length, row.SizeBytes);
        Assert.Equal(3, new[] { candidateKey, firstKey, row.StorageKey }.Distinct().Count());
        Assert.False(File.Exists(factory.StoredPath(candidateKey)));
        Assert.False(File.Exists(factory.StoredPath(firstKey)));
        Assert.True(File.Exists(factory.StoredPath(row.StorageKey)));
        Assert.Equal(second, await admin.GetByteArrayAsync($"{DocumentsUrl}/{row.Id}/content"));

        var logs = await factory.AuditLogsAsync(id);
        Assert.Equal(
            [
                CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded,
                CandidateAuditActions.StepSaved, CandidateAuditActions.StepSaved, CandidateAuditActions.StepSaved, CandidateAuditActions.StepSaved,
                CandidateAuditActions.DocumentUploaded, CandidateAuditActions.Submitted, CandidateAuditActions.AgreementGenerated,
                CandidateAuditActions.DocumentReplaced, CandidateAuditActions.DocumentReplaced,
            ],
            logs.Select(log => log.Action));
        Assert.Equal(AuditLog.CandidateActor, logs[1].Actor);
        Assert.Equal("RightToWork", logs[6].Reason);
        Assert.All(logs.TakeLast(2), log => Assert.Equal(logs[0].Actor, log.Actor));
        Assert.All(logs.TakeLast(2), log => Assert.Equal("IdDocs", log.Reason));
    }

    private static Document DocumentOfType(IEnumerable<Document> documents, short typeId) => documents.Single(document => document.DocumentTypeId == typeId);

    [Theory]
    [InlineData("contract.pdf", "application/pdf", "<html>not a pdf</html>")]
    [InlineData("contract.exe", "application/pdf", "%PDF-1.7 real signature, wrong extension")]
    [InlineData("contract.pdf", "image/png", "%PDF-1.7 real signature, wrong content type")]
    public async Task A_file_that_is_not_a_pdf_returns_400(string fileName, string contentType, string content)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        var filesBefore = factory.StoredFiles();

        using var response = await PostAdminUploadAsync(admin, id, Encoding.ASCII.GetBytes(content), DocumentTypeIds.HsDocs, fileName, contentType);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "file", "File must be a PDF.");
        await AssertNothingStoredAsync(id, filesBefore);
    }

    [Fact]
    public async Task A_missing_or_unknown_document_type_returns_400()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        var filesBefore = factory.StoredFiles();

        using var missing = await PostAdminUploadAsync(admin, id, Pdf(), documentTypeId: null);
        using var zero = await PostAdminUploadAsync(admin, id, Pdf(), documentTypeId: 0);
        using var nine = await PostAdminUploadAsync(admin, id, Pdf(), documentTypeId: 9);

        await AssertFieldErrorAsync(missing, HttpStatusCode.BadRequest, "documentTypeId", "Document type is required.");
        await AssertFieldErrorAsync(zero, HttpStatusCode.BadRequest, "documentTypeId", "Unknown document type.");
        await AssertFieldErrorAsync(nine, HttpStatusCode.BadRequest, "documentTypeId", "Unknown document type.");
        await AssertNothingStoredAsync(id, filesBefore);
    }

    [Fact]
    public async Task An_unknown_candidate_returns_404_and_stores_nothing()
    {
        using var admin = await AdminAsync();
        var filesBefore = factory.StoredFiles();

        using var response = await PostAdminUploadAsync(admin, Guid.NewGuid(), Pdf(), DocumentTypeIds.HsDocs);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }
}
