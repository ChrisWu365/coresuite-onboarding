using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.EmployeeActivationKit;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Completing offboarding: the final status, the ended assignments, and what stays.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeeOffboardingCompleteTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-06.8")]
    public async Task Completing_ends_the_active_assignments_sets_the_end_date_and_audits_each_change()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var started = await admin.NewSiteAsync();
        var future = await admin.NewSiteAsync();
        var earlier = await admin.NewSiteAsync();
        var ended = await AssignOkAsync(admin, employee.Id, earlier.Id);
        (await EndAsync(admin, employee.Id, ended.Id, "2025-04-01")).Dispose();
        var regular = await AssignOkAsync(admin, employee.Id, started.Id, "2025-03-01");
        // Starts after the offboarding date: it may not end before it starts.
        var notStarted = await AssignOkAsync(admin, employee.Id, future.Id, "2026-06-01");
        await StartOffboardingOkAsync(admin, employee.Id);

        var detail = await CompleteOffboardingOkAsync(admin, employee.Id);

        Assert.Equal(LifecycleStatus.Inactive, detail.LifecycleStatus);
        Assert.Equal(new DateOnly(2026, 3, 31), detail.EndDate);
        var rows = (await factory.AssignmentsOfAsync(employee.Id)).ToDictionary(row => row.Id);
        Assert.All(rows.Values, row => Assert.False(row.IsActive));
        Assert.Equal(new DateOnly(2026, 3, 31), rows[regular.Id].EndDate);
        Assert.Equal(new DateOnly(2026, 6, 1), rows[notStarted.Id].EndDate);
        Assert.Equal(new DateOnly(2025, 4, 1), rows[ended.Id].EndDate);
        var completed = Assert.Single(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingCompleted));
        Assert.Equal((nameof(LifecycleStatus.OffboardingInProgress), nameof(LifecycleStatus.Inactive)), (completed.FromStatus, completed.ToStatus));
        var endedAudits = await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.SiteAssignmentEnded);
        Assert.Equal(
            new[] { earlier.Name, started.Name, future.Name }.Order(StringComparer.Ordinal),
            endedAudits.Select(log => log.Reason!).Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-06.8")]
    public async Task Completing_without_assignments_succeeds_and_ends_nothing()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewOffboardingEmployeeAsync(admin);

        var detail = await CompleteOffboardingOkAsync(admin, employee.Id);

        Assert.Equal((LifecycleStatus.Inactive, new DateOnly(2026, 3, 31)), (detail.LifecycleStatus, detail.EndDate));
        Assert.Empty(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.SiteAssignmentEnded));
    }

    [Fact]
    [Trait("AC", "AC-06.8")]
    public async Task Another_employees_assignments_are_not_touched()
    {
        using var admin = await AdminAsync();
        var leaver = await factory.NewActiveEmployeeAsync(admin);
        var stayer = await factory.NewActiveEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        await AssignOkAsync(admin, leaver.Id, site.Id);
        await AssignOkAsync(admin, stayer.Id, site.Id);
        await StartOffboardingOkAsync(admin, leaver.Id);

        await CompleteOffboardingOkAsync(admin, leaver.Id);

        Assert.True(Assert.Single(await factory.AssignmentsOfAsync(stayer.Id)).IsActive);
    }

    [Fact]
    [Trait("AC", "AC-06.9")]
    public async Task After_completion_every_record_is_still_queryable_and_the_employee_is_listed_as_inactive()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        var site = await admin.NewSiteAsync();
        await AssignOkAsync(admin, employee.Id, site.Id);
        await ActivateOkAsync(admin, employee.Id, new { overrideReason = "Verbal agreement on file" });
        await StartOffboardingOkAsync(admin, employee.Id);

        await CompleteOffboardingOkAsync(admin, employee.Id);

        var detail = await EmployeeTestKit.GetDetailAsync(admin, employee.Id);
        Assert.Single(await factory.ContractsOfAsync(employee.Id));
        Assert.Single(await factory.AcksOfAsync(document.Id, employee.Id));
        Assert.Single(await factory.AssignmentsOfAsync(employee.Id));
        Assert.Contains(detail.History, entry => entry.Action == EmployeeAuditActions.Activated);
        Assert.Contains(detail.History, entry => entry.Action == EmployeeAuditActions.OffboardingCompleted);
        var inactive = await admin.GetFromJsonAsync<List<EmployeeSummary>>($"{EmployeesUrl}?lifecycleStatus=Inactive");
        Assert.Contains(inactive!, row => row.Id == employee.Id);
        var active = await admin.GetFromJsonAsync<List<EmployeeSummary>>($"{EmployeesUrl}?lifecycleStatus=Active");
        Assert.DoesNotContain(active!, row => row.Id == employee.Id);
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-06.10")]
    public async Task An_inactive_employee_gets_409_for_a_site_assignment_and_nothing_is_added()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewInactiveEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();

        using var response = await AssignAsync(admin, employee.Id, AssignBody(site.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("The employee is inactive.", await ErrorAsync(response, "status"));
        Assert.Empty(await factory.AssignmentsOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-06.10")]
    [Trait("AC", "AC-04.3")]
    public async Task An_inactive_employee_gets_409_employee_not_eligible_for_a_contract()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewInactiveEmployeeAsync(admin);

        using var response = await PostContractAsync(admin, employee.Id, Pdf());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(Contract.EmployeeNotEligible.Message, await ErrorAsync(response, "status"));
        // Only the signed contract of its active days: nothing was added.
        Assert.Equal(ContractStatus.Signed, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-06.10")]
    [Trait("AC", "AC-05.8")]
    public async Task An_inactive_employee_gets_409_for_an_h_and_s_assignment_and_assign_all_skips_them()
    {
        using var admin = await AdminAsync();
        var inactive = await factory.NewInactiveEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);

        using var listed = await AssignHsAsync(admin, document.Id, new { employeeIds = new[] { inactive.Id } });
        using var all = await AssignHsAsync(admin, document.Id, new { all = true });

        Assert.Equal(HttpStatusCode.Conflict, listed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Empty(await factory.AcksOfAsync(document.Id, inactive.Id));
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-06.12")]
    public async Task Two_simultaneous_completions_give_one_200_one_409_and_the_assignments_end_once()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        foreach (var _ in Enumerable.Range(0, 3))
        {
            await AssignOkAsync(admin, employee.Id, (await admin.NewSiteAsync()).Id);
        }

        await StartOffboardingOkAsync(admin, employee.Id);

        var responses = await Task.WhenAll(CompleteOffboardingAsync(admin, employee.Id), CompleteOffboardingAsync(admin, employee.Id));

        try
        {
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
            Assert.Single(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingCompleted));
            Assert.Equal(3, (await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.SiteAssignmentEnded)).Count);
            Assert.All(await factory.AssignmentsOfAsync(employee.Id), row => Assert.False(row.IsActive));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }
}
