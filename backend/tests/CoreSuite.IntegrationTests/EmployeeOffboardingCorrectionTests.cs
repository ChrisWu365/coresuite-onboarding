using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.CorrectionKit;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Cancelling an offboarding, changing its last day and the dashboard task for a passed last day (slice 46).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeOffboardingCorrectionTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static string Day(int fromToday) =>
        WorkCalendar.Today(DateTimeOffset.UtcNow).AddDays(fromToday).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    [Trait("AC", "AC-46.26")]
    public async Task Cancelling_returns_the_employee_to_active_and_records_the_planned_date()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        await EmployeeSiteKit.AssignOkAsync(admin, employee.Id, site.Id);
        await ContractKit.CreateContractOkAsync(admin, employee.Id);
        await StartOffboardingOkAsync(admin, employee.Id, new { offboardingDate = Day(-3), notes = "Leaving" });
        var assignment = Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        var contracts = (await factory.ContractsOfAsync(employee.Id)).Select(row => (row.Id, row.Status, row.UpdatedAt)).ToList();
        // The signed onboarding agreement and the one just created.
        Assert.Equal(2, contracts.Count);

        var detail = await OkDetailAsync(CancelAsync(admin, employee.Id));

        Assert.Equal(LifecycleStatus.Active, detail.LifecycleStatus);
        Assert.Null(detail.OffboardingDate);
        Assert.Null(detail.OffboardingNotes);
        var row = Assert.Single(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingCancelled));
        Assert.Equal(Day(-3), row.Reason);
        Assert.Equal("OffboardingInProgress", row.FromStatus);
        Assert.Equal("Active", row.ToStatus);
        Assert.Null(await factory.RawOffboardingNotesAsync(employee.Id));
        var assignmentAfter = Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        Assert.Equal(
            (assignment.Id, assignment.SiteId, assignment.StartDate, assignment.EndDate, assignment.UpdatedAt),
            (assignmentAfter.Id, assignmentAfter.SiteId, assignmentAfter.StartDate, assignmentAfter.EndDate, assignmentAfter.UpdatedAt));
        Assert.Equal(contracts, (await factory.ContractsOfAsync(employee.Id)).Select(row => (row.Id, row.Status, row.UpdatedAt)));
    }

    [Fact]
    [Trait("AC", "AC-46.28")]
    public async Task Changing_the_last_day_keeps_the_notes_and_the_same_date_writes_nothing()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        await StartOffboardingOkAsync(admin, employee.Id, new { offboardingDate = Day(5), notes = "Leaving" });

        var changed = await OkDetailAsync(ChangeLastDayAsync(admin, employee.Id, Day(9)));
        var again = await OkDetailAsync(ChangeLastDayAsync(admin, employee.Id, Day(9)));

        Assert.Equal(Day(9), changed.OffboardingDate!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Assert.Equal("Leaving", again.OffboardingNotes);
        var row = Assert.Single(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingDateChanged));
        Assert.Equal($"{Day(5)} to {Day(9)}", row.Reason);
    }

    [Fact]
    [Trait("AC", "AC-46.28")]
    public async Task A_last_day_before_a_reached_start_date_or_a_missing_one_is_refused()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var update = EmployeeTestKit.ValidUpdate();
        update["email"] = employee.Email;
        update["startDate"] = Day(-10);
        await OkDetailAsync(EmployeeTestKit.PutAsync(admin, employee.Id, update));
        await StartOffboardingOkAsync(admin, employee.Id, new { offboardingDate = Day(1) });

        using var early = await ChangeLastDayAsync(admin, employee.Id, Day(-11));
        using var missing = await admin.PutAsync(OffboardingUrl(employee.Id), new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));

        await PortalTestKit.AssertFieldErrorAsync(
            early, HttpStatusCode.BadRequest, "offboardingDate", "The last day cannot be before the employee's start date.");
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-46.28")]
    public async Task A_default_last_day_is_refused_as_a_required_last_day()
    {
        using var admin = await AdminAsync();
        var offboarding = await factory.NewOffboardingEmployeeAsync(admin);
        var active = await factory.NewActiveEmployeeAsync(admin);

        using var change = await ChangeLastDayAsync(admin, offboarding.Id, "0001-01-01");
        using var start = await admin.PostAsJsonAsync(OffboardingUrl(active.Id), new { offboardingDate = "0001-01-01" });

        await PortalTestKit.AssertFieldErrorAsync(change, HttpStatusCode.BadRequest, "offboardingDate", "Last day is required.");
        await PortalTestKit.AssertFieldErrorAsync(start, HttpStatusCode.BadRequest, "offboardingDate", "Last day is required.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("AC", "AC-46.29")]
    [Trait("AC", "AC-46.31")]
    public async Task Outside_an_offboarding_both_answer_409_and_an_unknown_employee_404(bool inactive)
    {
        using var admin = await AdminAsync();
        var id = inactive ? (await factory.NewInactiveEmployeeAsync(admin)).Id : (await factory.NewActiveEmployeeAsync(admin)).Id;
        var rows = (await factory.EmployeeAuditAsync(id)).Count;

        using var cancel = await CancelAsync(admin, id);
        using var change = await ChangeLastDayAsync(admin, id, Day(3));
        using var unknownCancel = await CancelAsync(admin, Guid.NewGuid());
        using var unknownChange = await ChangeLastDayAsync(admin, Guid.NewGuid(), Day(3));

        Assert.Equal(HttpStatusCode.Conflict, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, change.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownCancel.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownChange.StatusCode);
        Assert.Equal(rows, (await factory.EmployeeAuditAsync(id)).Count);
    }

    [Fact]
    [Trait("AC", "AC-46.31")]
    public async Task Both_need_a_signed_in_member_with_employees_manage()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewOffboardingEmployeeAsync(admin);
        using var anonymous = factory.CreateClient();
        using var staff = await factory.CreateStaffClientAsync();

        foreach (var (client, expected) in new[] { (anonymous, HttpStatusCode.Unauthorized), (staff, HttpStatusCode.Forbidden) })
        {
            using var cancel = await CancelAsync(client, employee.Id);
            using var change = await ChangeLastDayAsync(client, employee.Id, Day(3));
            Assert.Equal(expected, cancel.StatusCode);
            Assert.Equal(expected, change.StatusCode);
        }
    }

    [Fact]
    [Trait("AC", "AC-46.30")]
    public async Task The_dashboard_lists_passed_last_days_longest_overdue_first_but_not_today()
    {
        using var admin = await AdminAsync();
        var recent = await factory.NewActiveEmployeeAsync(admin);
        var oldest = await factory.NewActiveEmployeeAsync(admin);
        var today = await factory.NewActiveEmployeeAsync(admin);
        await StartOffboardingOkAsync(admin, recent.Id, new { offboardingDate = Day(-1) });
        // A name and a date no other test of the shared database has.
        var update = EmployeeTestKit.ValidUpdate($"Longest Overdue {Guid.NewGuid():N}");
        update["email"] = oldest.Email;
        var named = await OkDetailAsync(EmployeeTestKit.PutAsync(admin, oldest.Id, update));
        await StartOffboardingOkAsync(admin, oldest.Id, new { offboardingDate = "2000-01-01" });
        await StartOffboardingOkAsync(admin, today.Id, new { offboardingDate = Day(0) });
        var day = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var expected = await factory.QueryAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            db.Employees.Where(row => row.LifecycleStatus == LifecycleStatus.OffboardingInProgress
                && row.OffboardingDate < day).OrderBy(row => row.OffboardingDate).ThenBy(row => row.Id)));

        var task = Assert.Single((await DashboardKit.OverviewAsync(admin)).Compliance, row => row.Kind == DashboardTaskKind.LastDayPassed);

        Assert.True(task.Overdue);
        Assert.Equal(expected.Count, task.Count);
        Assert.Equal(expected.Take(3).Select(row => row.FullName), task.Names);
        Assert.Equal(named.FullName, task.Names[0]);
        Assert.Null(task.SubjectId);
    }

    [Fact]
    [Trait("AC", "AC-46.30")]
    public async Task The_task_for_a_passed_last_day_needs_employees_read()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        await StartOffboardingOkAsync(admin, employee.Id, new { offboardingDate = "2019-01-01" });

        using var without = await admin.SendWithoutAsync(HttpMethod.Get, DashboardKit.OverviewUrl, [PermissionKey.EmployeesRead], null);

        Assert.DoesNotContain("LastDayPassed", await without.Content.ReadAsStringAsync());
    }
}
