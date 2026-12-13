using System.Net;
using CoreSuite.Modules.Hr.Contracts;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An <c>Active</c> employee is still offered contracts and H&amp;S documents.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeActiveEligibilityTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-04.1")]
    public async Task An_active_employee_can_get_a_new_contract()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);

        var contract = await CreateContractOkAsync(admin, employee.Id, "Variation");

        Assert.Equal(ContractStatus.ReadyToSend, contract.Status);
    }

    [Fact]
    [Trait("AC", "AC-05.8")]
    public async Task An_active_employee_can_be_assigned_an_hs_document_by_id()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);

        var result = await AssignHsOkAsync(admin, document.Id, employee.Id);

        Assert.Equal(1, result.AssignedCount);
        Assert.Single(await factory.AcksOfAsync(document.Id, employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.8")]
    public async Task Assign_all_includes_an_active_employee()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);

        using var response = await AssignHsAsync(admin, document.Id, new { all = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(await factory.AcksOfAsync(document.Id, employee.Id));
        // Assigning to everyone queues a link email per employee of the shared database; leave the outbox as found.
        await factory.DrainOutboxAsync();
    }
}
