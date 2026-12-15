using System.Globalization;
using CoreSuite.Modules.Hr.Auditing;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Completing offboarding closes scheduled assignment ends at the earlier of their own end and the offboarding date.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeOffboardingScheduledEndTests(ApiFactory factory)
{
    private static string Day(int offset) => NzToday().AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    [Trait("AC", "AC-26.14")]
    public async Task A_scheduled_end_after_the_offboarding_date_becomes_the_offboarding_date_and_an_earlier_one_stays()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var after = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id);
        var before = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id);
        (await EndAsync(admin, employee.Id, after.Id, Day(90))).Dispose();
        (await EndAsync(admin, employee.Id, before.Id, Day(10))).Dispose();
        await StartOffboardingOkAsync(admin, employee.Id, new { offboardingDate = Day(60) });

        await CompleteOffboardingOkAsync(admin, employee.Id);

        var rows = (await factory.AssignmentsOfAsync(employee.Id)).ToDictionary(row => row.Id);
        Assert.All(rows.Values, row => Assert.False(row.IsActive));
        Assert.Equal(NzToday().AddDays(60), rows[after.Id].EndDate);
        Assert.Equal(NzToday().AddDays(10), rows[before.Id].EndDate);
        // Two rows for scheduling the ends plus one per assignment closed by the completion.
        Assert.Equal(4, (await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.SiteAssignmentEnded)).Count);
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    public async Task A_lapsed_assignment_is_closed_quietly_at_completion_without_a_new_audit_row_or_a_new_end_date()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id);
        (await EndAsync(admin, employee.Id, assignment.Id, Day(1))).Dispose();
        var lapsedEnd = NzToday().AddDays(-1);
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.employee_sites SET end_date = {lapsedEnd} WHERE id = {assignment.Id}"));
        await StartOffboardingOkAsync(admin, employee.Id, new { offboardingDate = Day(5) });
        var auditBefore = (await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.SiteAssignmentEnded)).Count;

        await CompleteOffboardingOkAsync(admin, employee.Id);

        var row = Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        Assert.False(row.IsActive);
        Assert.Equal(lapsedEnd, row.EndDate);
        Assert.Equal(auditBefore, (await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.SiteAssignmentEnded)).Count);
    }
}
