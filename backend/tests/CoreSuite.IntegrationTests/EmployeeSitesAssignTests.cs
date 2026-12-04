using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

[Collection(SharedApiDefinition.Name)]
public class EmployeeSitesAssignTests(ApiFactory factory)
{
    [Fact]
    public async Task Assigning_creates_an_active_assignment_and_an_audit_row()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await factory.NewSiteAsync(admin);

        using var response = await AssignAsync(admin, employee.Id, AssignBody(site.Id, "2025-03-01", " Cook "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<EmployeeSiteResponse>())!;
        Assert.Equal(employee.Id, body.EmployeeId);
        Assert.Equal(site.Id, body.SiteId);
        Assert.Equal(site.Name, body.SiteName);
        Assert.Equal("Cook", body.RoleAtSite);
        Assert.Equal(new DateOnly(2025, 3, 1), body.StartDate);
        Assert.Null(body.EndDate);
        Assert.True(body.IsActive);
        var row = Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        Assert.Equal(body.Id, row.Id);
        var audit = Assert.Single(await factory.EmployeeAuditAsync(employee.Id));
        Assert.Equal(EmployeeAuditActions.SiteAssigned, audit.Action);
        Assert.Equal(site.Name, audit.Reason);
        Assert.True(Guid.TryParse(audit.Actor, out _));
    }

    [Fact]
    public async Task A_missing_role_is_stored_as_empty_text()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await factory.NewSiteAsync(admin);

        using var response = await AssignAsync(admin, employee.Id, new { siteId = site.Id, startDate = "2025-03-01" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(string.Empty, Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).RoleAtSite);
    }

    [Fact]
    public async Task An_inactive_site_returns_409_and_writes_nothing()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await factory.NewSiteAsync(admin, active: false);

        using var response = await AssignAsync(admin, employee.Id, AssignBody(site.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "status"));
        Assert.Empty(await factory.AssignmentsOfAsync(employee.Id));
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-03.30")]
    public async Task An_unknown_site_returns_404()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);

        using var response = await AssignAsync(admin, employee.Id, AssignBody(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("The site does not exist.", problem.GetProperty("detail").GetString());
        Assert.Empty(await factory.AssignmentsOfAsync(employee.Id));
    }

    [Fact]
    public async Task An_unknown_employee_returns_404()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var site = await factory.NewSiteAsync(admin);

        using var response = await AssignAsync(admin, Guid.NewGuid(), AssignBody(site.Id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_second_active_assignment_at_the_same_site_returns_409()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await factory.NewSiteAsync(admin);
        await AssignOkAsync(admin, employee.Id, site.Id);

        using var response = await AssignAsync(admin, employee.Id, AssignBody(site.Id, "2025-05-01"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "status"));
        Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
    }

    [Fact]
    public async Task An_employee_can_work_at_two_sites_and_two_employees_at_one_site()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var first = await factory.NewEmployeeAsync(admin);
        var second = await factory.NewEmployeeAsync(admin);
        var siteA = await factory.NewSiteAsync(admin);
        var siteB = await factory.NewSiteAsync(admin);

        await AssignOkAsync(admin, first.Id, siteA.Id);
        await AssignOkAsync(admin, first.Id, siteB.Id);
        await AssignOkAsync(admin, second.Id, siteA.Id);

        Assert.Equal(2, (await factory.AssignmentsOfAsync(first.Id)).Count);
        Assert.Single(await factory.AssignmentsOfAsync(second.Id));
    }

    [Fact]
    public async Task Assigning_again_after_the_end_creates_a_new_row_and_keeps_the_old_one()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await factory.NewSiteAsync(admin);
        var first = await AssignOkAsync(admin, employee.Id, site.Id);
        using (var ended = await EndAsync(admin, employee.Id, first.Id))
        {
            Assert.Equal(HttpStatusCode.OK, ended.StatusCode);
        }

        var second = await AssignOkAsync(admin, employee.Id, site.Id, "2025-06-01");

        Assert.NotEqual(first.Id, second.Id);
        // Raw SQL: the ended row is still in the table, ended and unchanged.
        var rows = await factory.QueryAsync(db => db.Database.SqlQuery<RawAssignment>($"""
            SELECT id AS "Id", is_active AS "IsActive", end_date AS "EndDate"
            FROM hr.employee_sites WHERE employee_id = {employee.Id} ORDER BY start_date
            """).ToListAsync());
        Assert.Equal(2, rows.Count);
        Assert.Equal(first.Id, rows[0].Id);
        Assert.False(rows[0].IsActive);
        Assert.Equal(new DateOnly(2025, 4, 1), rows[0].EndDate);
        Assert.Equal(second.Id, rows[1].Id);
        Assert.True(rows[1].IsActive);
    }

    [Theory]
    [InlineData("siteId", "00000000-0000-0000-0000-000000000000")]
    [InlineData("roleAtSite", "TOO LONG")]
    [InlineData("startDate", "0001-01-01")]
    public async Task Invalid_fields_return_400_under_their_own_key(string field, string value)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await factory.NewSiteAsync(admin);
        var body = new Dictionary<string, object?>
        {
            ["siteId"] = site.Id,
            ["roleAtSite"] = "Cook",
            ["startDate"] = "2025-03-01",
        };
        body[field] = field switch
        {
            "siteId" => Guid.Parse(value),
            "roleAtSite" => new string('r', 101),
            _ => value,
        };

        using var response = await AssignAsync(admin, employee.Id, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, field));
        Assert.Empty(await factory.AssignmentsOfAsync(employee.Id));
    }

    private sealed record RawAssignment(Guid Id, bool IsActive, DateOnly? EndDate);
}
