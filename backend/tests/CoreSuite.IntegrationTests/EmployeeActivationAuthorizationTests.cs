using System.Net;
using CoreSuite.Modules.Hr.Employees;
using static CoreSuite.IntegrationTests.EmployeeActivationKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The activate endpoint is for administrators only, and a refused request changes nothing.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeeActivationAuthorizationTests(ApiFactory factory)
{
    private async Task AssertRefusedAsync(HttpClient client, HttpStatusCode expected)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewSignedEmployeeAsync(admin);

        using var response = await ActivateAsync(client, employee.Id);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(LifecycleStatus.OnboardingInProgress, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
        Assert.Empty(await factory.ActivationAuditAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-06.18")]
    public async Task An_unauthenticated_request_returns_401()
    {
        using var client = factory.CreateClient();

        await AssertRefusedAsync(client, HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("AC", "AC-06.18")]
    public async Task A_user_without_the_admin_role_gets_403()
    {
        using var client = await factory.CreateStaffClientAsync();

        await AssertRefusedAsync(client, HttpStatusCode.Forbidden);
    }
}
