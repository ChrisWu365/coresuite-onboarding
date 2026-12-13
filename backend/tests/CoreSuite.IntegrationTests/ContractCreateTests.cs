using System.Net;
using System.Net.Http.Json;
using System.Text;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Contracts;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An administrator uploading an unsigned contract for an employee.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractCreateTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-04.1")]
    public async Task A_valid_upload_creates_a_ready_to_send_contract_with_an_employee_document_and_an_audit_row()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var pdf = Pdf();

        using var response = await PostContractAsync(admin, employee.Id, pdf, "  Employment agreement  ", @"C:\hr\Jane agreement.PDF");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ContractResponse>())!;
        Assert.Equal(employee.Id, body.EmployeeId);
        Assert.Equal("Employment agreement", body.Title);
        Assert.Equal(ContractStatus.ReadyToSend, body.Status);
        Assert.Equal(DocumentTypeIds.EmploymentContracts, body.UnsignedDocument.DocumentTypeId);
        Assert.Equal("EmploymentContracts", body.UnsignedDocument.DocumentTypeCode);
        Assert.Equal("Jane agreement.PDF", body.UnsignedDocument.OriginalFileName);
        Assert.Equal(pdf.Length, body.UnsignedDocument.SizeBytes);
        Assert.Null(body.SignedDocument);
        Assert.Null(body.SentAt);
        Assert.Null(body.SignedAt);
        Assert.Null(body.ExpiresOn);

        var row = Assert.Single(await factory.ContractsOfAsync(employee.Id));
        Assert.Equal(body.Id, row.Id);
        Assert.Equal(ContractStatus.ReadyToSend, row.Status);
        Assert.Equal(body.UnsignedDocument.Id, row.UnsignedDocumentId);
        var document = Assert.Single(await factory.EmployeeDocumentsAsync(employee.Id));
        Assert.Equal(row.UnsignedDocumentId, document.Id);
        Assert.Equal(employee.Id, document.EmployeeId);
        Assert.Null(document.CandidateId);
        Assert.DoesNotContain(PdfMarker, Encoding.Latin1.GetString(await File.ReadAllBytesAsync(factory.StoredPath(document.StorageKey))));

        var log = Assert.Single(await factory.ContractAuditAsync(row.Id));
        Assert.Equal(ContractAuditActions.Created, log.Action);
        Assert.Null(log.FromStatus);
        Assert.Equal("ReadyToSend", log.ToStatus);
        Assert.Equal(row.CreatedBy, log.Actor);
        // The employee's own history stays free of contract rows.
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));

        var detail = await GetDetailAsync(admin, employee.Id);
        Assert.Contains(detail.Documents, listed => listed.Id == body.UnsignedDocument.Id);
    }

    private const int TenMegabytes = 10 * 1024 * 1024;

    [Theory]
    [InlineData("blank title", "title")]
    [InlineData("missing title", "title")]
    [InlineData("title of 201 characters", "title")]
    [InlineData("not a pdf", "file")]
    [InlineData("empty file", "file")]
    [InlineData("file over 10 MB", "file")]
    [InlineData("missing file", "file")]
    [Trait("AC", "AC-04.2")]
    public async Task An_invalid_upload_returns_400_with_a_field_error_and_creates_nothing(string kind, string field)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var filesBefore = factory.StoredFiles();

        using var response = kind switch
        {
            "blank title" => await PostContractAsync(admin, employee.Id, Pdf(), "   "),
            "missing title" => await PostContractAsync(admin, employee.Id, Pdf(), null),
            "title of 201 characters" => await PostContractAsync(admin, employee.Id, Pdf(), new string('t', 201)),
            "not a pdf" => await PostContractAsync(admin, employee.Id, Encoding.ASCII.GetBytes("plain text"), fileName: "agreement.txt", contentType: "text/plain"),
            "empty file" => await PostContractAsync(admin, employee.Id, []),
            "file over 10 MB" => await PostContractAsync(admin, employee.Id, Pdf(TenMegabytes + 1)),
            _ => await PostContractAsync(admin, employee.Id, null),
        };

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out _), $"{kind}: expected an error under '{field}'.");
        Assert.Empty(await factory.ContractsOfAsync(employee.Id));
        Assert.Empty(await factory.EmployeeDocumentsAsync(employee.Id));
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-04.2")]
    public async Task A_title_of_200_characters_is_accepted()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);

        var contract = await CreateContractOkAsync(admin, employee.Id, new string('t', 200));

        Assert.Equal(200, contract.Title.Length);
    }

    [Fact]
    [Trait("AC", "AC-04.4")]
    [Trait("AC", "AC-04.16")]
    public async Task A_second_contract_is_kept_next_to_the_first_and_the_list_is_newest_first()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var first = await CreateContractOkAsync(admin, employee.Id, "Initial agreement");
        var second = await CreateContractOkAsync(admin, employee.Id, "Renewal");

        var listed = (await admin.GetFromJsonAsync<List<ContractResponse>>(ContractsUrl(employee.Id)))!;

        Assert.Equal([second.Id, first.Id], listed.Select(contract => contract.Id));
        Assert.Equal(["Renewal", "Initial agreement"], listed.Select(contract => contract.Title));
        Assert.All(listed, contract => Assert.Equal(ContractStatus.ReadyToSend, contract.Status));
        Assert.Equal(first.UnsignedDocument.Id, listed[1].UnsignedDocument.Id);
        Assert.Equal(2, (await factory.ContractsOfAsync(employee.Id)).Count);
    }

    [Fact]
    [Trait("AC", "AC-04.16")]
    public async Task An_employee_without_contracts_gets_an_empty_list()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);

        using var response = await admin.GetAsync(ContractsUrl(employee.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.Content.ReadFromJsonAsync<List<ContractResponse>>())!);
    }

    [Fact]
    [Trait("AC", "AC-04.16")]
    public async Task Another_employees_contracts_are_not_listed()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var other = await factory.NewLegacyEmployeeAsync(admin);
        await CreateContractOkAsync(admin, other.Id);

        var listed = (await admin.GetFromJsonAsync<List<ContractResponse>>(ContractsUrl(employee.Id)))!;

        Assert.Empty(listed);
    }

    [Fact]
    [Trait("AC", "AC-04.5")]
    public async Task An_unknown_employee_returns_404_for_upload_and_list_and_stores_nothing()
    {
        using var admin = await AdminAsync();
        var filesBefore = factory.StoredFiles();

        using var upload = await PostContractAsync(admin, Guid.NewGuid(), Pdf());
        using var list = await admin.GetAsync(ContractsUrl(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, list.StatusCode);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }
}
