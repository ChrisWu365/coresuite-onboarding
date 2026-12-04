using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Employees;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

[Collection(SharedApiDefinition.Name)]
public class EmployeeSitesEndTests(ApiFactory factory)
{
    [Fact]
    public async Task Ending_deactivates_the_assignment_and_writes_an_audit_row()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await factory.NewSiteAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, site.Id);

        using var response = await EndAsync(admin, employee.Id, assignment.Id, "2025-04-01");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<EmployeeSiteResponse>())!;
        Assert.Equal(assignment.Id, body.Id);
        Assert.False(body.IsActive);
        Assert.Equal(new DateOnly(2025, 4, 1), body.EndDate);
        Assert.Equal(site.Name, body.SiteName);
        var row = Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        Assert.False(row.IsActive);
        Assert.Equal(new DateOnly(2025, 4, 1), row.EndDate);
        var audit = await factory.EmployeeAuditAsync(employee.Id);
        Assert.Equal([EmployeeAuditActions.SiteAssigned, EmployeeAuditActions.SiteAssignmentEnded], audit.Select(log => log.Action));
        Assert.Equal(site.Name, audit[1].Reason);
    }

    [Fact]
    public async Task Ending_on_the_start_date_is_allowed()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await factory.NewSiteAsync(admin)).Id, "2025-03-01");

        using var response = await EndAsync(admin, employee.Id, assignment.Id, "2025-03-01");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Ending_twice_returns_409_and_keeps_the_first_end_date()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await factory.NewSiteAsync(admin)).Id);
        using (await EndAsync(admin, employee.Id, assignment.Id, "2025-04-01"))
        {
        }

        using var again = await EndAsync(admin, employee.Id, assignment.Id, "2025-05-01");

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.NotNull(await ErrorAsync(again, "status"));
        Assert.Equal(new DateOnly(2025, 4, 1), Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).EndDate);
        Assert.Equal(2, (await factory.EmployeeAuditAsync(employee.Id)).Count);
    }

    [Fact]
    public async Task An_end_date_before_the_start_date_returns_400()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await factory.NewSiteAsync(admin)).Id, "2025-03-01");

        using var response = await EndAsync(admin, employee.Id, assignment.Id, "2025-02-28");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "endDate"));
        Assert.True(Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).IsActive);
    }

    [Fact]
    public async Task A_missing_end_date_returns_400()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await factory.NewSiteAsync(admin)).Id);

        using var response = await admin.PostAsJsonAsync(EndUrl(employee.Id, assignment.Id), new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).IsActive);
    }

    [Fact]
    public async Task An_assignment_of_another_employee_returns_404_and_is_not_ended()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var owner = await factory.NewEmployeeAsync(admin);
        var other = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, owner.Id, (await factory.NewSiteAsync(admin)).Id);

        using var response = await EndAsync(admin, other.Id, assignment.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(Assert.Single(await factory.AssignmentsOfAsync(owner.Id)).IsActive);
    }

    [Fact]
    public async Task Unknown_employee_or_assignment_returns_404()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);

        using var unknownEmployee = await EndAsync(admin, Guid.NewGuid(), Guid.NewGuid());
        using var unknownAssignment = await EndAsync(admin, employee.Id, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, unknownEmployee.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownAssignment.StatusCode);
    }
}
