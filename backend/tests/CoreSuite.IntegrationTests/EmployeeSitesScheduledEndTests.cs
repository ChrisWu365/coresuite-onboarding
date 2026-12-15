using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.Sites.ListSiteAssignments;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Scheduled assignment ends (AC-26.10 to AC-26.15): open through the end date, derived on read, saved by the next write.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeSitesScheduledEndTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static string Day(int offset) => NzToday().AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The stored state of a scheduled end whose day has passed: still flagged open, end date in the past.
    private Task<int> LapseAsync(Guid assignmentId) =>
        factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.employee_sites SET end_date = {NzToday().AddDays(-1)} WHERE id = {assignmentId}"));

    private static async Task<List<SiteAssignmentResponse>> SiteListAsync(HttpClient admin, Guid siteId) =>
        (await admin.GetFromJsonAsync<List<SiteAssignmentResponse>>($"/api/admin/sites/{siteId}/assignments"))!;

    private static async Task<List<EmployeeSummary>> EmployeesAtAsync(HttpClient admin, Guid siteId) =>
        (await admin.GetFromJsonAsync<List<EmployeeSummary>>($"{EmployeesUrl}?siteId={siteId}"))!;

    private async Task<(HttpClient Admin, Guid EmployeeId, Guid SiteId, EmployeeSiteResponse Assignment)> NewAssignmentAsync()
    {
        var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        return (admin, employee.Id, site.Id, await AssignOkAsync(admin, employee.Id, site.Id, "2025-03-01"));
    }

    [Fact]
    [Trait("AC", "AC-26.10")]
    public async Task Ending_with_a_future_date_returns_200_keeps_the_assignment_active_and_audits_it()
    {
        var (admin, employeeId, _, assignment) = await NewAssignmentAsync();
        using var _ = admin;

        using var response = await EndAsync(admin, employeeId, assignment.Id, Day(7));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<EmployeeSiteResponse>())!;
        Assert.True(body.IsActive);
        Assert.Equal(NzToday().AddDays(7), body.EndDate);
        var row = Assert.Single(await factory.AssignmentsOfAsync(employeeId));
        Assert.True(row.IsActive);
        Assert.Equal(NzToday().AddDays(7), row.EndDate);
        Assert.Contains(await factory.EmployeeAuditAsync(employeeId), log => log.Action == EmployeeAuditActions.SiteAssignmentEnded);
    }

    [Fact]
    [Trait("AC", "AC-26.10")]
    public async Task Ending_today_keeps_the_assignment_active_through_today()
    {
        var (admin, employeeId, _, assignment) = await NewAssignmentAsync();
        using var _ = admin;

        using var response = await EndAsync(admin, employeeId, assignment.Id, Day(0));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<EmployeeSiteResponse>())!.IsActive);
    }

    [Fact]
    [Trait("AC", "AC-26.10")]
    [Trait("AC", "AC-26.11")]
    public async Task A_scheduled_assignment_counts_as_active_everywhere_until_its_end_passes_and_as_ended_after()
    {
        var (admin, employeeId, siteId, assignment) = await NewAssignmentAsync();
        using var _ = admin;
        (await EndAsync(admin, employeeId, assignment.Id, Day(5))).Dispose();

        Assert.True(Assert.Single((await GetDetailAsync(admin, employeeId)).Assignments).IsActive);
        Assert.True(Assert.Single(await SiteListAsync(admin, siteId)).IsActive);
        var listed = Assert.Single(await EmployeesAtAsync(admin, siteId));
        Assert.Equal(siteId, Assert.Single(listed.ActiveSites).SiteId);

        await LapseAsync(assignment.Id);

        var ended = Assert.Single((await GetDetailAsync(admin, employeeId)).Assignments);
        Assert.False(ended.IsActive);
        Assert.Equal(NzToday().AddDays(-1), ended.EndDate);
        Assert.False(Assert.Single(await SiteListAsync(admin, siteId)).IsActive);
        Assert.Empty(await EmployeesAtAsync(admin, siteId));
        var summary = (await admin.GetFromJsonAsync<List<EmployeeSummary>>(EmployeesUrl))!.Single(row => row.Id == employeeId);
        Assert.Empty(summary.ActiveSites);
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    [Trait("AC", "AC-27.1")]
    public async Task Ending_a_lapsed_assignment_saves_the_close_answers_409_and_writes_no_audit_row()
    {
        var (admin, employeeId, _, assignment) = await NewAssignmentAsync();
        using var _ = admin;
        (await EndAsync(admin, employeeId, assignment.Id, Day(2))).Dispose();
        await LapseAsync(assignment.Id);
        var auditBefore = (await factory.EmployeeAuditAsync(employeeId)).Count;

        using var response = await EndAsync(admin, employeeId, assignment.Id, Day(3));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "status"));
        var row = Assert.Single(await factory.AssignmentsOfAsync(employeeId));
        Assert.False(row.IsActive);
        Assert.Equal(NzToday().AddDays(-1), row.EndDate);
        Assert.Equal(auditBefore, (await factory.EmployeeAuditAsync(employeeId)).Count);
    }

    [Fact]
    [Trait("AC", "AC-26.12")]
    public async Task Ending_again_before_the_scheduled_end_passes_replaces_it_and_audits_each_change()
    {
        var (admin, employeeId, _, assignment) = await NewAssignmentAsync();
        using var _ = admin;
        (await EndAsync(admin, employeeId, assignment.Id, Day(7))).Dispose();

        using var earlier = await EndAsync(admin, employeeId, assignment.Id, Day(2));
        using var later = await EndAsync(admin, employeeId, assignment.Id, Day(30));

        Assert.Equal(HttpStatusCode.OK, earlier.StatusCode);
        Assert.Equal(HttpStatusCode.OK, later.StatusCode);
        var row = Assert.Single(await factory.AssignmentsOfAsync(employeeId));
        Assert.True(row.IsActive);
        Assert.Equal(NzToday().AddDays(30), row.EndDate);
        Assert.Equal(3, (await factory.EmployeeAuditAsync(employeeId)).Count(log => log.Action == EmployeeAuditActions.SiteAssignmentEnded));
    }

    [Fact]
    [Trait("AC", "AC-26.13")]
    [Trait("AC", "AC-27.1")]
    public async Task An_end_before_the_start_returns_400_and_leaves_a_scheduled_end_and_the_audit_alone()
    {
        var (admin, employeeId, _, assignment) = await NewAssignmentAsync();
        using var _ = admin;
        (await EndAsync(admin, employeeId, assignment.Id, Day(7))).Dispose();
        var auditBefore = (await factory.EmployeeAuditAsync(employeeId)).Count;

        using var response = await EndAsync(admin, employeeId, assignment.Id, "2025-02-28");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "endDate"));
        Assert.Equal(NzToday().AddDays(7), Assert.Single(await factory.AssignmentsOfAsync(employeeId)).EndDate);
        Assert.Equal(auditBefore, (await factory.EmployeeAuditAsync(employeeId)).Count);
    }

    [Fact]
    [Trait("AC", "AC-26.15")]
    [Trait("AC", "AC-27.1")]
    public async Task Assigning_the_same_site_while_a_scheduled_end_is_pending_returns_409_until_the_end_is_brought_forward()
    {
        var (admin, employeeId, siteId, assignment) = await NewAssignmentAsync();
        using var _ = admin;
        (await EndAsync(admin, employeeId, assignment.Id, Day(7))).Dispose();
        var auditBefore = (await factory.EmployeeAuditAsync(employeeId)).Count;

        using var refused = await AssignAsync(admin, employeeId, AssignBody(siteId, "2025-03-01"));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Single(await factory.AssignmentsOfAsync(employeeId));
        Assert.Equal(auditBefore, (await factory.EmployeeAuditAsync(employeeId)).Count);
        (await EndAsync(admin, employeeId, assignment.Id, Day(-1))).Dispose();
        using var accepted = await AssignAsync(admin, employeeId, AssignBody(siteId, "2025-03-01"));
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    public async Task Assigning_the_same_site_after_the_scheduled_end_passed_saves_the_old_close_and_creates_a_new_row()
    {
        var (admin, employeeId, siteId, assignment) = await NewAssignmentAsync();
        using var _ = admin;
        (await EndAsync(admin, employeeId, assignment.Id, Day(2))).Dispose();
        await LapseAsync(assignment.Id);

        using var response = await AssignAsync(admin, employeeId, AssignBody(siteId, "2025-03-01"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var rows = await factory.AssignmentsOfAsync(employeeId);
        Assert.Equal(2, rows.Count);
        var old = rows.Single(row => row.Id == assignment.Id);
        Assert.False(old.IsActive);
        Assert.Equal(NzToday().AddDays(-1), old.EndDate);
        Assert.True(rows.Single(row => row.Id != assignment.Id).IsActive);
    }
}
