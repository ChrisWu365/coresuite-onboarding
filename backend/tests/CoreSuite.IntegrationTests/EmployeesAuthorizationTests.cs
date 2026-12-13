using System.Net;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The employee endpoints are for administrators only, and a refused request changes nothing.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeesAuthorizationTests(ApiFactory factory)
{
    private async Task AssertAllRefusedAsync(HttpClient client, HttpStatusCode expected)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var before = await factory.EmployeeAsync(employee.Id);

        using var list = await client.GetAsync(EmployeesUrl);
        using var get = await client.GetAsync($"{EmployeesUrl}/{employee.Id}");
        using var put = await PutAsync(client, employee.Id, ValidUpdate());

        Assert.Equal(expected, list.StatusCode);
        Assert.Equal(expected, get.StatusCode);
        Assert.Equal(expected, put.StatusCode);
        var after = await factory.EmployeeAsync(employee.Id);
        Assert.Equal(before.FullName, after.FullName);
        Assert.Equal(before.Phone, after.Phone);
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }

    [Fact]
    public async Task Unauthenticated_requests_return_401()
    {
        using var client = factory.CreateClient();

        await AssertAllRefusedAsync(client, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_user_without_the_admin_role_gets_403()
    {
        using var client = await factory.CreateStaffClientAsync();

        await AssertAllRefusedAsync(client, HttpStatusCode.Forbidden);
    }
}
