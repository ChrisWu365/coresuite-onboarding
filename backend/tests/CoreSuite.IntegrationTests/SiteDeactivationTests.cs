using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Sites;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Deactivating a site that still has active assignments: confirm first, then end them all with it.</summary>
[Collection(SharedApiDefinition.Name)]
public class SiteDeactivationTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<bool> SiteIsActiveAsync(Guid siteId) =>
        await factory.QueryAsync(db => db.Sites.AsNoTracking().Where(site => site.Id == siteId).Select(site => site.IsActive).SingleAsync());

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [Trait("AC", "AC-01.32")]
    public async Task Deactivating_a_site_with_active_assignments_without_the_flag_returns_409_with_the_count_and_changes_nothing(
        bool? flag)
    {
        using var admin = await AdminAsync();
        var site = await factory.NewSiteAsync(admin);
        var first = await factory.NewEmployeeAsync(admin);
        var second = await factory.NewEmployeeAsync(admin);
        await AssignOkAsync(admin, first.Id, site.Id);
        await AssignOkAsync(admin, second.Id, site.Id);

        using var response = await SetActiveAsync(admin, site.Id, isActive: false, endActiveAssignments: flag);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, problem.GetProperty("activeAssignmentCount").GetInt32());
        Assert.NotEmpty(problem.GetProperty("errors").GetProperty("status")[0].GetString()!);
        Assert.True(await SiteIsActiveAsync(site.Id));
        Assert.True(Assert.Single(await factory.AssignmentsOfAsync(first.Id)).IsActive);
        Assert.True(Assert.Single(await factory.AssignmentsOfAsync(second.Id)).IsActive);
        Assert.Single(await factory.EmployeeAuditAsync(first.Id));
    }

    [Fact]
    [Trait("AC", "AC-01.33")]
    public async Task Deactivating_with_the_flag_ends_every_active_assignment_with_an_audit_row_each()
    {
        using var admin = await AdminAsync();
        var site = await factory.NewSiteAsync(admin);
        var started = await factory.NewEmployeeAsync(admin);
        var notYetStarted = await factory.NewEmployeeAsync(admin);
        var alreadyEnded = await factory.NewEmployeeAsync(admin);
        var today = NzToday();
        var future = today.AddDays(30);
        await AssignOkAsync(admin, started.Id, site.Id, "2025-03-01");
        await AssignOkAsync(admin, notYetStarted.Id, site.Id, future.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        var ended = await AssignOkAsync(admin, alreadyEnded.Id, site.Id, "2025-03-01");
        (await EndAsync(admin, alreadyEnded.Id, ended.Id, "2025-04-01")).Dispose();

        using var response = await SetActiveAsync(admin, site.Id, isActive: false, endActiveAssignments: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await response.Content.ReadFromJsonAsync<SiteResponse>())!.IsActive);
        Assert.False(await SiteIsActiveAsync(site.Id));
        var row = Assert.Single(await factory.AssignmentsOfAsync(started.Id));
        Assert.False(row.IsActive);
        Assert.Equal(today, row.EndDate);
        // Not started yet: it may not end before it starts, so it ends on its start date.
        var futureRow = Assert.Single(await factory.AssignmentsOfAsync(notYetStarted.Id));
        Assert.False(futureRow.IsActive);
        Assert.Equal(future, futureRow.EndDate);
        // An assignment that had ended before keeps its own end date and gets no second audit row.
        Assert.Equal(new DateOnly(2025, 4, 1), Assert.Single(await factory.AssignmentsOfAsync(alreadyEnded.Id)).EndDate);
        Assert.Equal(2, (await factory.EmployeeAuditAsync(alreadyEnded.Id)).Count);
        var audit = await factory.EmployeeAuditAsync(started.Id);
        Assert.Equal([EmployeeAuditActions.SiteAssigned, EmployeeAuditActions.SiteAssignmentEnded], audit.Select(log => log.Action));
        Assert.Equal(site.Name, audit[1].Reason);
        Assert.Equal(EmployeeAuditActions.SiteAssignmentEnded, (await factory.EmployeeAuditAsync(notYetStarted.Id))[1].Action);
    }

    [Fact]
    [Trait("AC", "AC-01.33")]
    public async Task A_site_without_active_assignments_deactivates_without_the_flag_and_can_be_activated_again()
    {
        using var admin = await AdminAsync();
        var site = await factory.NewSiteAsync(admin);
        var employee = await factory.NewEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, site.Id);
        (await EndAsync(admin, employee.Id, assignment.Id)).Dispose();

        using var deactivated = await SetActiveAsync(admin, site.Id, isActive: false);
        using var activated = await SetActiveAsync(admin, site.Id, isActive: true);

        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        Assert.True(await SiteIsActiveAsync(site.Id));
    }

    [Fact]
    [Trait("AC", "AC-01.32")]
    public async Task Activating_a_site_does_not_need_the_flag_and_ends_nothing()
    {
        using var admin = await AdminAsync();
        var site = await factory.NewSiteAsync(admin);
        var employee = await factory.NewEmployeeAsync(admin);
        await AssignOkAsync(admin, employee.Id, site.Id);

        using var response = await SetActiveAsync(admin, site.Id, isActive: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).IsActive);
    }
}
