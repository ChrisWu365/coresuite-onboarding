using System.Net;
using static CoreSuite.IntegrationTests.ContractKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The contract endpoints are for administrators only, and a refused request changes nothing.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
[Trait("AC", "AC-04.18")]
public class ContractAuthorizationTests(ApiFactory factory)
{
    private async Task AssertRefusedAsync(HttpClient client, HttpStatusCode expected)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        var filesBefore = factory.StoredFiles();

        using var list = await client.GetAsync(ContractsUrl(employee.Id));
        using var create = await PostContractAsync(client, employee.Id, PortalTestKit.Pdf());
        using var cancel = await CancelAsync(client, contract.Id);

        Assert.Equal(expected, list.StatusCode);
        Assert.Equal(expected, create.StatusCode);
        Assert.Equal(expected, cancel.StatusCode);
        Assert.Equal(CoreSuite.Modules.Hr.Contracts.ContractStatus.ReadyToSend, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    public async Task Unauthenticated_requests_return_401()
    {
        using var client = factory.CreateClient();

        await AssertRefusedAsync(client, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_user_without_the_admin_role_gets_403()
    {
        using var client = await factory.CreateStaffClientAsync();

        await AssertRefusedAsync(client, HttpStatusCode.Forbidden);
    }
}
