using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Assignment dates: no start before the employee's own start, no end in the future.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeeSitesDateTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<Guid> EmployeeStartingAsync(HttpClient admin, string startDate)
    {
        var employee = await factory.NewEmployeeAsync(admin);
        var body = ValidUpdate();
        body["email"] = (await factory.EmployeeAsync(employee.Id)).Email;
        body["startDate"] = startDate;
        using var update = await PutAsync(admin, employee.Id, body);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        return employee.Id;
    }

    [Fact]
    [Trait("AC", "AC-03.31")]
    public async Task A_start_date_before_the_employees_start_date_returns_400_and_writes_nothing()
    {
        using var admin = await AdminAsync();
        var employeeId = await EmployeeStartingAsync(admin, "2025-06-01");
        var site = await factory.NewSiteAsync(admin);

        using var response = await AssignAsync(admin, employeeId, AssignBody(site.Id, "2025-05-31"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "startDate"));
        Assert.Empty(await factory.AssignmentsOfAsync(employeeId));
        Assert.DoesNotContain(await factory.EmployeeAuditAsync(employeeId), log => log.Action == EmployeeAuditActions.SiteAssigned);
    }

    [Fact]
    [Trait("AC", "AC-03.31")]
    public async Task A_start_date_on_the_employees_start_date_and_a_future_start_date_are_allowed()
    {
        using var admin = await AdminAsync();
        var employeeId = await EmployeeStartingAsync(admin, "2025-06-01");

        using var onStart = await AssignAsync(admin, employeeId, AssignBody((await factory.NewSiteAsync(admin)).Id, "2025-06-01"));
        using var future = await AssignAsync(admin, employeeId, AssignBody((await factory.NewSiteAsync(admin)).Id, "2099-01-01"));

        Assert.Equal(HttpStatusCode.Created, onStart.StatusCode);
        Assert.Equal(HttpStatusCode.Created, future.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-03.31")]
    public async Task An_employee_without_a_start_date_accepts_any_start_date()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        using var response = await AssignAsync(admin, employee.Id, AssignBody((await factory.NewSiteAsync(admin)).Id, "1999-01-01"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-03.32")]
    public async Task An_end_date_after_today_in_Auckland_returns_400_and_keeps_the_assignment_active()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await factory.NewSiteAsync(admin)).Id, "2025-03-01");

        using var response = await EndAsync(admin, employee.Id, assignment.Id, NzToday().AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "endDate"));
        Assert.True(Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).IsActive);
    }

    [Fact]
    [Trait("AC", "AC-03.32")]
    public async Task An_end_date_of_today_in_Auckland_is_allowed()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await factory.NewSiteAsync(admin)).Id, "2025-03-01");

        using var response = await EndAsync(admin, employee.Id, assignment.Id, NzToday().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("""{ "roleAtSite": "Cook", "startDate": "2025-03-01" }""")]
    [InlineData("""{ "siteId": "{site}", "roleAtSite": "Cook" }""")]
    [Trait("AC", "AC-03.31")]
    public async Task A_missing_site_or_start_date_is_rejected_not_read_as_a_default_value(string template)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await factory.NewSiteAsync(admin);
        using var content = new StringContent(template.Replace("{site}", site.Id.ToString()), System.Text.Encoding.UTF8, "application/json");

        using var response = await admin.PostAsync(SitesUrl(employee.Id), content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await factory.AssignmentsOfAsync(employee.Id));
    }
}
