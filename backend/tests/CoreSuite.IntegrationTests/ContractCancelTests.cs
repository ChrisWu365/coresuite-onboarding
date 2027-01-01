using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Contracts;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Cancelling a contract, and downloading its PDFs.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractCancelTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-04.14")]
    public async Task Cancelling_a_ready_to_send_contract_sets_cancelled_audits_it_and_keeps_the_pdf_downloadable()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var pdf = Pdf();
        var contract = await CreateContractOkAsync(admin, employee.Id, pdf: pdf);

        using var response = await CancelAsync(admin, contract.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ContractResponse>())!;
        Assert.Equal(contract.Id, body.Id);
        Assert.Equal(ContractStatus.Cancelled, body.Status);
        Assert.Equal(ContractStatus.Cancelled, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
        var logs = await factory.ContractAuditAsync(contract.Id);
        Assert.Equal([ContractAuditActions.Created, ContractAuditActions.Cancelled], logs.Select(log => log.Action));
        Assert.Equal("ReadyToSend", logs[1].FromStatus);
        Assert.Equal("Cancelled", logs[1].ToStatus);
        Assert.Equal(pdf, await admin.GetByteArrayAsync($"{DocumentsUrl}/{contract.UnsignedDocument.Id}/content"));
        var listed = (await admin.GetFromJsonAsync<List<ContractResponse>>(ContractsUrl(employee.Id)))!;
        Assert.Equal(ContractStatus.Cancelled, Assert.Single(listed).Status);
    }

    [Fact]
    [Trait("AC", "AC-04.14")]
    public async Task Cancelling_a_sent_contract_is_allowed()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        // No endpoint sends a contract yet (a later cycle adds it), so the stored status is the test's input.
        await factory.MoveToAsync(ContractStatus.Sent, contract.Id);

        using var response = await CancelAsync(admin, contract.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var log = (await factory.ContractAuditAsync(contract.Id)).Last();
        Assert.Equal(ContractAuditActions.Cancelled, log.Action);
        Assert.Equal("Sent", log.FromStatus);
    }

    [Theory]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Signed)]
    [InlineData(ContractStatus.Expired)]
    [Trait("AC", "AC-04.12")]
    [Trait("AC", "AC-04.14")]
    public async Task Cancelling_a_contract_in_a_final_status_returns_409_and_changes_nothing(ContractStatus status)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        await factory.MoveToAsync(status, contract.Id);

        using var response = await CancelAsync(admin, contract.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("This is not possible while the status of the contract is", await EmployeeSiteKit.ErrorAsync(response, "status"));
        Assert.Equal(status, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
        Assert.Equal([ContractAuditActions.Created], (await factory.ContractAuditAsync(contract.Id)).Select(log => log.Action));
    }

    [Fact]
    [Trait("AC", "AC-04.14")]
    public async Task Cancelling_twice_returns_409_the_second_time_with_one_audit_row()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        using var first = await CancelAsync(admin, contract.Id);

        using var second = await CancelAsync(admin, contract.Id);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Single(await factory.ContractAuditAsync(contract.Id), log => log.Action == ContractAuditActions.Cancelled);
    }

    [Fact]
    [Trait("AC", "AC-04.14")]
    public async Task Cancelling_an_unknown_contract_returns_404()
    {
        using var admin = await AdminAsync();

        using var response = await CancelAsync(admin, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-04.17")]
    public async Task Both_contract_pdfs_stream_through_the_document_endpoint_as_attachments()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var unsigned = Pdf(2000);
        var contract = await CreateContractOkAsync(admin, employee.Id, pdf: unsigned);
        // No endpoint signs a contract yet: the domain transition gives the contract a real SignedContracts document.
        await factory.MoveToAsync(ContractStatus.Signed, contract.Id);
        var signedId = Assert.Single(await factory.ContractsOfAsync(employee.Id)).SignedDocumentId;

        using var first = await admin.GetAsync($"{DocumentsUrl}/{contract.UnsignedDocument.Id}/content");
        using var second = await admin.GetAsync($"{DocumentsUrl}/{signedId}/content");

        foreach (var response in new[] { first, second })
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        }

        Assert.Equal(unsigned, await first.Content.ReadAsByteArrayAsync());
        using var anonymous = factory.CreateClient();
        using var refused = await anonymous.GetAsync($"{DocumentsUrl}/{contract.UnsignedDocument.Id}/content");
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }
}
