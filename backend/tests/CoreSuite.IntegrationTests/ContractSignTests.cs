using System.Net;
using System.Net.Http.Json;
using System.Text;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Contracts;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Uploading the signed PDF: the contract becomes Signed, and every refusal stores nothing.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractSignTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<(HttpClient Admin, Guid EmployeeId, Guid ContractId)> SentContractAsync()
    {
        var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        await factory.MoveToAsync(ContractStatus.Sent, contract.Id);
        return (admin, employee.Id, contract.Id);
    }

    [Fact]
    [Trait("AC", "AC-04.10")]
    public async Task Uploading_the_signed_pdf_signs_the_contract_and_stores_it_as_an_employee_document()
    {
        var (admin, employeeId, contractId) = await SentContractAsync();
        using var _ = admin;
        var pdf = Pdf(2000);
        var signedAfter = DateTimeOffset.UtcNow.AddSeconds(-5);

        using var response = await SignAsync(admin, contractId, pdf);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ContractResponse>())!;
        Assert.Equal(ContractStatus.Signed, body.Status);
        var stored = Assert.Single(await factory.ContractsOfAsync(employeeId));
        Assert.Equal(ContractStatus.Signed, stored.Status);
        Assert.True(stored.SignedAt > signedAfter && stored.SignedAt <= DateTimeOffset.UtcNow);
        Assert.Equal(TimeSpan.Zero, stored.SignedAt!.Value.Offset);
        var signedId = stored.SignedDocumentId!.Value;
        Assert.Equal(signedId, body.SignedDocument!.Id);
        var document = Assert.Single(await factory.EmployeeDocumentsAsync(employeeId), row => row.Id == signedId);
        Assert.Equal(DocumentTypeIds.SignedContracts, document.DocumentTypeId);
        Assert.Equal(employeeId, document.EmployeeId);
        Assert.Equal(pdf, await admin.GetByteArrayAsync($"{DocumentsUrl}/{signedId}/content"));
        var log = (await factory.ContractAuditAsync(contractId)).Last();
        Assert.Equal(ContractAuditActions.ContractSigned, log.Action);
        Assert.Equal("Sent", log.FromStatus);
        Assert.Equal("Signed", log.ToStatus);
    }

    [Fact]
    [Trait("AC", "AC-04.13")]
    public async Task Signing_does_not_change_the_employees_lifecycle_status()
    {
        var (admin, employeeId, contractId) = await SentContractAsync();
        using var _ = admin;
        var before = (await factory.EmployeeAsync(employeeId)).LifecycleStatus;

        using var response = await SignAsync(admin, contractId, Pdf());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before, (await factory.EmployeeAsync(employeeId)).LifecycleStatus);
    }

    [Theory]
    [InlineData(ContractStatus.ReadyToSend)]
    [InlineData(ContractStatus.Signed)]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Expired)]
    [Trait("AC", "AC-04.11")]
    public async Task Signing_a_contract_that_is_not_sent_returns_409_and_stores_nothing(ContractStatus status)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        if (status != ContractStatus.ReadyToSend)
        {
            await factory.MoveToAsync(status, contract.Id);
        }

        var documentsBefore = (await factory.EmployeeDocumentsAsync(employee.Id)).Count;
        var filesBefore = factory.StoredFiles();
        var auditBefore = (await factory.ContractAuditAsync(contract.Id)).Count;

        using var response = await SignAsync(admin, contract.Id, Pdf());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("This is not possible while the status of the contract is", await EmployeeSiteKit.ErrorAsync(response, "status"));
        Assert.Equal(documentsBefore, (await factory.EmployeeDocumentsAsync(employee.Id)).Count);
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal(auditBefore, (await factory.ContractAuditAsync(contract.Id)).Count);
        Assert.Equal(status, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-04.15")]
    public async Task Signing_a_lapsed_sent_contract_records_the_expiry_returns_409_and_stores_nothing()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        await factory.MoveToLapsedSentAsync(contract.Id);
        var documentsBefore = (await factory.EmployeeDocumentsAsync(employee.Id)).Count;
        var filesBefore = factory.StoredFiles();

        using var response = await SignAsync(admin, contract.Id, Pdf());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("now Expired", await EmployeeSiteKit.ErrorAsync(response, "status"));
        Assert.Equal(ContractStatus.Expired, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
        var log = Assert.Single(await factory.ContractAuditAsync(contract.Id), row => row.Action == ContractAuditActions.Expired);
        Assert.Equal("Sent", log.FromStatus);
        Assert.Equal("Expired", log.ToStatus);
        Assert.Equal(documentsBefore, (await factory.EmployeeDocumentsAsync(employee.Id)).Count);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-04.10")]
    public async Task A_file_that_is_not_a_pdf_returns_400_and_the_contract_stays_sent()
    {
        var (admin, employeeId, contractId) = await SentContractAsync();
        using var _ = admin;
        var filesBefore = factory.StoredFiles();

        using var response = await SignAsync(admin, contractId, Encoding.ASCII.GetBytes("plain text"), "signed.txt", "text/plain");
        using var missing = await SignAsync(admin, contractId, null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(ContractStatus.Sent, Assert.Single(await factory.ContractsOfAsync(employeeId)).Status);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-04.18")]
    public async Task Signing_an_unknown_contract_returns_404()
    {
        using var admin = await AdminAsync();

        using var response = await SignAsync(admin, Guid.NewGuid(), Pdf());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-04.18")]
    public async Task Unauthenticated_signed_upload_returns_401_and_changes_nothing()
    {
        var (admin, employeeId, contractId) = await SentContractAsync();
        using var _ = admin;
        using var anonymous = factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        using var response = await SignAsync(anonymous, contractId, Pdf());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(ContractStatus.Sent, Assert.Single(await factory.ContractsOfAsync(employeeId)).Status);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-04.18")]
    public async Task A_user_without_a_membership_cannot_upload_a_signed_pdf()
    {
        var (admin, employeeId, contractId) = await SentContractAsync();
        using var _ = admin;
        using var staff = await factory.CreateStaffClientAsync();
        var filesBefore = factory.StoredFiles();

        using var response = await SignAsync(staff, contractId, Pdf());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ContractStatus.Sent, Assert.Single(await factory.ContractsOfAsync(employeeId)).Status);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }
}
