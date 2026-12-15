using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using CoreSuite.Modules.Hr.Auditing;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Site deactivation and scheduled assignment ends: the earlier date wins and a lapsed end is not "active".</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteDeactivationScheduledEndTests(ApiFactory factory)
{
    private static string Day(int offset) => NzToday().AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    [Trait("AC", "AC-26.14")]
    public async Task Deactivating_with_the_flag_brings_every_later_scheduled_end_forward_to_today()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var site = await admin.NewSiteAsync();
        var later = await factory.NewEmployeeAsync(admin);
        var earlier = await factory.NewEmployeeAsync(admin);
        var laterRow = await AssignOkAsync(admin, later.Id, site.Id);
        var earlierRow = await AssignOkAsync(admin, earlier.Id, site.Id);
        (await EndAsync(admin, later.Id, laterRow.Id, Day(30))).Dispose();
        (await EndAsync(admin, earlier.Id, earlierRow.Id, Day(2))).Dispose();

        using var response = await SetActiveAsync(admin, site.Id, false, true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var laterStored = Assert.Single(await factory.AssignmentsOfAsync(later.Id));
        var earlierStored = Assert.Single(await factory.AssignmentsOfAsync(earlier.Id));
        Assert.False(laterStored.IsActive);
        Assert.Equal(NzToday(), laterStored.EndDate);
        Assert.False(earlierStored.IsActive);
        // A scheduled end can only be today or later while the row is open, so "the earlier of its end and today" is today.
        Assert.Equal(NzToday(), earlierStored.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    public async Task A_lapsed_assignment_is_not_counted_asks_for_no_confirmation_and_gets_no_ended_audit_row()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var site = await admin.NewSiteAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var row = await AssignOkAsync(admin, employee.Id, site.Id);
        (await EndAsync(admin, employee.Id, row.Id, Day(2))).Dispose();
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.employee_sites SET end_date = {NzToday().AddDays(-1)} WHERE id = {row.Id}"));
        var endedAuditsBefore = (await factory.EmployeeAuditAsync(employee.Id)).Count(log => log.Action == EmployeeAuditActions.SiteAssignmentEnded);

        using var response = await SetActiveAsync(admin, site.Id, false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        Assert.False(stored.IsActive);
        Assert.Equal(NzToday().AddDays(-1), stored.EndDate);
        Assert.Equal(endedAuditsBefore, (await factory.EmployeeAuditAsync(employee.Id)).Count(log => log.Action == EmployeeAuditActions.SiteAssignmentEnded));
    }
}
