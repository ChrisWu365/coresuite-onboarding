using System.Globalization;
using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Assignment dates: no start before the employee's own start, a future end date is a scheduled end (AC-03.32 is superseded by AC-26.10).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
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
        var site = await admin.NewSiteAsync();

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

        using var onStart = await AssignAsync(admin, employeeId, AssignBody((await admin.NewSiteAsync()).Id, "2025-06-01"));
        using var future = await AssignAsync(admin, employeeId, AssignBody((await admin.NewSiteAsync()).Id, "2099-01-01"));

        Assert.Equal(HttpStatusCode.Created, onStart.StatusCode);
        Assert.Equal(HttpStatusCode.Created, future.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-03.31")]
    public async Task An_employee_without_a_start_date_accepts_any_start_date()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        using var response = await AssignAsync(admin, employee.Id, AssignBody((await admin.NewSiteAsync()).Id, "1999-01-01"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-26.10")]
    public async Task An_end_date_after_today_in_Auckland_is_accepted_and_keeps_the_assignment_active()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id, "2025-03-01");
        var tomorrow = NzToday().AddDays(1);

        using var response = await EndAsync(admin, employee.Id, assignment.Id, tomorrow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        Assert.True(row.IsActive);
        Assert.Equal(tomorrow, row.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.10")]
    [Trait("AC", "AC-26.11")]
    public async Task An_end_date_of_today_keeps_the_assignment_active_and_yesterday_closes_it()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var today = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id, "2025-03-01");
        var yesterday = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id, "2025-03-01");

        using var onToday = await EndAsync(admin, employee.Id, today.Id, NzToday().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using var onYesterday = await EndAsync(admin, employee.Id, yesterday.Id, NzToday().AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        Assert.Equal(HttpStatusCode.OK, onToday.StatusCode);
        Assert.Equal(HttpStatusCode.OK, onYesterday.StatusCode);
        var rows = (await factory.AssignmentsOfAsync(employee.Id)).ToDictionary(row => row.Id);
        Assert.True(rows[today.Id].IsActive);
        Assert.False(rows[yesterday.Id].IsActive);
    }

    [Theory]
    [InlineData("""{ "roleAtSite": "Cook", "startDate": "2025-03-01" }""")]
    [InlineData("""{ "siteId": "{site}", "roleAtSite": "Cook" }""")]
    [Trait("AC", "AC-03.31")]
    public async Task A_missing_site_or_start_date_is_rejected_not_read_as_a_default_value(string template)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        using var content = new StringContent(template.Replace("{site}", site.Id.ToString()), System.Text.Encoding.UTF8, "application/json");

        using var response = await admin.PostAsync(SitesUrl(employee.Id), content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await factory.AssignmentsOfAsync(employee.Id));
    }
}
