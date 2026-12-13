using System.Net;
using System.Net.Http.Json;
using System.Text;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.EmployeeUploadKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An administrator uploading documents for an employee.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeUploadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData(DocumentTypeIds.IdDocs, "IdDocs")]
    [InlineData(DocumentTypeIds.Qualifications, "Qualifications")]
    [InlineData(DocumentTypeIds.Other, "Other")]
    public async Task An_allowed_type_is_stored_encrypted_listed_on_the_detail_and_audited(short typeId, string code)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var before = (await factory.EmployeeDocumentsAsync(employee.Id)).Count;
        var pdf = Pdf();

        using var response = await PostEmployeeUploadAsync(admin, employee.Id, pdf, typeId, @"C:\hr\Scan 1.PDF");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<DocumentResponse>())!;
        Assert.Equal(typeId, body.DocumentTypeId);
        Assert.Equal(code, body.DocumentTypeCode);
        Assert.Equal("Scan 1.PDF", body.OriginalFileName);
        Assert.Equal(pdf.Length, body.SizeBytes);

        var rows = await factory.EmployeeDocumentsAsync(employee.Id);
        Assert.Equal(before + 1, rows.Count);
        var row = Assert.Single(rows, document => document.Id == body.Id);
        Assert.Null(row.CandidateId);
        Assert.Equal(employee.Id, row.EmployeeId);
        Assert.DoesNotContain(PdfMarker, Encoding.Latin1.GetString(await File.ReadAllBytesAsync(factory.StoredPath(row.StorageKey))));
        Assert.Equal(pdf, await admin.GetByteArrayAsync($"{DocumentsUrl}/{body.Id}/content"));

        var detail = await GetDetailAsync(admin, employee.Id);
        Assert.Contains(detail.Documents, document => document.Id == body.Id && document.DocumentTypeCode == code);

        var log = Assert.Single(await factory.EmployeeAuditAsync(employee.Id));
        Assert.Equal(EmployeeAuditActions.DocumentUploaded, log.Action);
        Assert.Equal(code, log.Reason);
        Assert.Equal(row.CreatedBy, log.Actor);
        Assert.True(Guid.TryParse(log.Actor, out _));
        Assert.Null(log.FromStatus);
        Assert.Null(log.ToStatus);
    }

    [Theory]
    [InlineData(DocumentTypeIds.CandidateDocs)]
    [InlineData(DocumentTypeIds.EmploymentContracts)]
    [InlineData(DocumentTypeIds.SignedContracts)]
    [InlineData(DocumentTypeIds.HsDocs)]
    public async Task A_type_that_is_not_allowed_for_employees_returns_400(short typeId)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var filesBefore = factory.StoredFiles();
        var rowsBefore = (await factory.EmployeeDocumentsAsync(employee.Id)).Count;

        using var response = await PostEmployeeUploadAsync(admin, employee.Id, Pdf(), typeId);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "documentTypeId", "This document type cannot be uploaded for an employee.");
        Assert.Equal(rowsBefore, (await factory.EmployeeDocumentsAsync(employee.Id)).Count);
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }

    [Fact]
    public async Task A_missing_or_unknown_type_returns_400()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var filesBefore = factory.StoredFiles();

        using var missing = await PostEmployeeUploadAsync(admin, employee.Id, Pdf(), documentTypeId: null);
        using var unknown = await PostEmployeeUploadAsync(admin, employee.Id, Pdf(), documentTypeId: 99);

        await AssertFieldErrorAsync(missing, HttpStatusCode.BadRequest, "documentTypeId", "Document type is required.");
        await AssertFieldErrorAsync(unknown, HttpStatusCode.BadRequest, "documentTypeId", "Unknown document type.");
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }

    [Fact]
    public async Task A_file_that_is_not_a_pdf_returns_400()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var filesBefore = factory.StoredFiles();

        using var response = await PostEmployeeUploadAsync(
            admin, employee.Id, Encoding.ASCII.GetBytes("<html>not a pdf</html>"), DocumentTypeIds.IdDocs, "scan.pdf");

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "file", "File must be a PDF.");
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }

    [Fact]
    public async Task An_unknown_employee_returns_404_and_stores_nothing()
    {
        using var admin = await AdminAsync();
        var filesBefore = factory.StoredFiles();

        using var response = await PostEmployeeUploadAsync(admin, Guid.NewGuid(), Pdf(), DocumentTypeIds.IdDocs);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    public async Task Two_uploads_of_the_same_type_keep_two_documents_and_two_files()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var first = Pdf(2000);
        var second = Pdf(3000);

        using var one = await PostEmployeeUploadAsync(admin, employee.Id, first, DocumentTypeIds.Other, "one.pdf");
        using var two = await PostEmployeeUploadAsync(admin, employee.Id, second, DocumentTypeIds.Other, "two.pdf");

        Assert.Equal(HttpStatusCode.Created, one.StatusCode);
        Assert.Equal(HttpStatusCode.Created, two.StatusCode);
        var ids = new[] { (await one.Content.ReadFromJsonAsync<DocumentResponse>())!.Id, (await two.Content.ReadFromJsonAsync<DocumentResponse>())!.Id };
        Assert.NotEqual(ids[0], ids[1]);
        var rows = (await factory.EmployeeDocumentsAsync(employee.Id)).Where(document => ids.Contains(document.Id)).ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => Assert.True(File.Exists(factory.StoredPath(row.StorageKey))));
        Assert.Equal(first, await admin.GetByteArrayAsync($"{DocumentsUrl}/{ids[0]}/content"));
        Assert.Equal(second, await admin.GetByteArrayAsync($"{DocumentsUrl}/{ids[1]}/content"));
        Assert.Equal(
            [EmployeeAuditActions.DocumentUploaded, EmployeeAuditActions.DocumentUploaded],
            (await factory.EmployeeAuditAsync(employee.Id)).Select(log => log.Action));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Refused_requests_return_401_or_403_and_store_nothing(bool authenticatedWithoutAdminRole)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        using var client = authenticatedWithoutAdminRole ? await factory.CreateStaffClientAsync() : factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        using var response = await PostEmployeeUploadAsync(client, employee.Id, Pdf(), DocumentTypeIds.IdDocs);

        Assert.Equal(authenticatedWithoutAdminRole ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }
}
