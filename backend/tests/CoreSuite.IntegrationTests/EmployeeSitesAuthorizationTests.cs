using System.Net;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The assignment endpoints are for administrators only, and a refused request changes nothing.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeeSitesAuthorizationTests(ApiFactory factory)
{
    private async Task AssertRefusedAsync(HttpClient client, HttpStatusCode expected)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await factory.NewSiteAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, site.Id);
        var other = await factory.NewSiteAsync(admin);

        using var assign = await AssignAsync(client, employee.Id, AssignBody(other.Id));
        using var end = await EndAsync(client, employee.Id, assignment.Id);

        Assert.Equal(expected, assign.StatusCode);
        Assert.Equal(expected, end.StatusCode);
        var rows = await factory.AssignmentsOfAsync(employee.Id);
        Assert.Single(rows);
        Assert.True(rows[0].IsActive);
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
