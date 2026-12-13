using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The offboarding endpoints are for administrators only, and a refused request changes nothing.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeOffboardingAuthorizationTests(ApiFactory factory)
{
    private async Task AssertRefusedAsync(HttpClient client, HttpStatusCode expected)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var active = await factory.NewActiveEmployeeAsync(admin);
        var leaving = await factory.NewOffboardingEmployeeAsync(admin);

        using var start = await StartOffboardingAsync(client, active.Id);
        using var complete = await CompleteOffboardingAsync(client, leaving.Id);

        Assert.Equal(expected, start.StatusCode);
        Assert.Equal(expected, complete.StatusCode);
        Assert.Equal(LifecycleStatus.Active, (await factory.EmployeeAsync(active.Id)).LifecycleStatus);
        Assert.Equal(LifecycleStatus.OffboardingInProgress, (await factory.EmployeeAsync(leaving.Id)).LifecycleStatus);
        Assert.Empty(await factory.AuditOfAsync(active.Id, EmployeeAuditActions.OffboardingStarted));
        Assert.Empty(await factory.AuditOfAsync(leaving.Id, EmployeeAuditActions.OffboardingCompleted));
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
