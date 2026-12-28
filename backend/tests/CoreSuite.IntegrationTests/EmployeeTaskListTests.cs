using CoreSuite.SharedKernel;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployees;
using static CoreSuite.IntegrationTests.DashboardSeed;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 47: a task's list holds exactly the people the dashboard counted, seeded with near misses of each rule.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeTaskListTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static DateTimeOffset Ago(int days) => Now.AddDays(-days);

    private IFieldProtector Protector => factory.Services.GetRequiredService<IFieldProtector>();

    private sealed record Seen(DashboardTask? Task, IReadOnlyList<EmployeeSummary> List);

    private Task<Seen> RunAsync(EmployeeTask task, DashboardTaskKind kind, Func<HrDbContext, Task> seed) =>
        factory.InEmptyDatabaseAsync(async db =>
        {
            await seed(db);
            await db.SaveChangesAsync();
            var overview = await new DashboardOverviewHandler(db, FakeMember.All).HandleAsync(CancellationToken.None);
            var list = await new ListEmployeesHandler(db, FakeMember.All, Protector).HandleAsync(new EmployeeListQuery { Task = task }, CancellationToken.None);
            return new Seen(overview.Compliance.SingleOrDefault(row => row.Kind == kind), list.Value.Items);
        });

    private static string[] Names(Seen seen) => [.. seen.List.Select(row => row.FullName)];

    [Fact]
    [Trait("AC", "AC-47.5")]
    public async Task The_visa_list_holds_the_lapsed_ones_and_not_one_expiring_today_or_without_a_visa()
    {
        var today = EmployeeSiteKit.NzToday();
        var seen = await RunAsync(EmployeeTask.VisaExpired, DashboardTaskKind.VisaExpired, async db =>
        {
            await AddActiveEmployeeAsync(db, "Lapsed", today.AddDays(-1));
            await AddOffboardingEmployeeAsync(db, "Leaving-lapsed", today.AddDays(5), today.AddDays(-3));
            await AddActiveEmployeeAsync(db, "Today", today);
            await AddActiveEmployeeAsync(db, "Citizen");
        });

        Assert.Equal(["Leaving-lapsed", "Lapsed"], Names(seen));
        Assert.Equal(2, seen.Task!.Count);
    }

    [Fact]
    [Trait("AC", "AC-47.5")]
    [Trait("AC", "AC-46.30")]
    public async Task The_last_day_list_holds_only_offboarding_people_whose_last_day_has_passed()
    {
        var today = EmployeeSiteKit.NzToday();
        var id = Guid.Empty;
        var seen = await RunAsync(EmployeeTask.LastDayPassed, DashboardTaskKind.LastDayPassed, async db =>
        {
            var passed = await AddActiveEmployeeAsync(db, "Passed");
            passed.StartOffboarding(today.AddDays(-1), null, today);
            id = passed.Id;
            await AddOffboardingEmployeeAsync(db, "Last-day-today", today);
            await AddOffboardingEmployeeAsync(db, "Later", today.AddDays(3));
            await AddActiveEmployeeAsync(db, "Staying");
        });

        Assert.Equal(["Passed"], Names(seen));
        Assert.Equal((1, id), (seen.Task!.Count, seen.Task.SubjectId!.Value));
    }

    [Fact]
    [Trait("AC", "AC-47.6")]
    [Trait("AC", "AC-47.5")]
    public async Task Contracts_count_each_employee_once_oldest_sent_first_and_skip_lapsed_ones()
    {
        var seen = await RunAsync(EmployeeTask.ContractsAwaitingSignature, DashboardTaskKind.ContractsAwaitingSignature, async db =>
        {
            var (ann, bob, gone) = (await AddActiveEmployeeAsync(db, "Ann"), await AddActiveEmployeeAsync(db, "Bob"), await AddActiveEmployeeAsync(db, "Lapsed"));
            await AddSentContractAsync(db, bob, Ago(5));
            await AddSentContractAsync(db, ann, Ago(9));
            await AddSentContractAsync(db, ann, Ago(1));
            await AddSentContractAsync(db, gone, Ago(20), EmployeeSiteKit.NzToday().AddDays(-1));
        });

        Assert.Equal(["Bob", "Ann"], Names(seen));
        Assert.Equal(2, seen.Task!.Count);
        Assert.Equal(["Ann", "Bob"], seen.Task.Names);
        Assert.InRange(Math.Abs((seen.Task.Since!.Value - Ago(9)).TotalSeconds), 0, 5);
    }

    [Fact]
    [Trait("AC", "AC-47.4")]
    public async Task One_employee_with_two_open_contracts_is_the_subject_of_the_task()
    {
        var id = Guid.Empty;
        var seen = await RunAsync(EmployeeTask.ContractsAwaitingSignature, DashboardTaskKind.ContractsAwaitingSignature, async db =>
        {
            var ann = await AddActiveEmployeeAsync(db, "Ann");
            id = ann.Id;
            await AddSentContractAsync(db, ann, Ago(2));
            await AddSentContractAsync(db, ann, Ago(1));
        });

        Assert.Equal(1, seen.Task!.Count);
        Assert.Equal(id, seen.Task.SubjectId);
    }

    [Fact]
    [Trait("AC", "AC-47.5")]
    public async Task The_health_and_safety_list_skips_superseded_versions_and_inactive_employees()
    {
        var seen = await RunAsync(EmployeeTask.HsOutstanding, DashboardTaskKind.HsOutstanding, async db =>
        {
            var fire = await AddHsDocumentAsync(db, "Fire safety");
            AddHsPending(db, await AddActiveEmployeeAsync(db, "Old-version"), fire, 1, Ago(9));
            AddHsPending(db, await AddOffboardingEmployeeAsync(db, "Leaving", EmployeeSiteKit.NzToday().AddDays(5)), fire, 1, Ago(8));
            await PublishHsVersionAsync(db, fire);
            AddHsPending(db, await AddActiveEmployeeAsync(db, "Current"), fire, 2, Ago(1));
            AddHsPending(db, await AddOffboardingEmployeeAsync(db, "Inactive-current", EmployeeSiteKit.NzToday().AddDays(5)), fire, 2, Ago(1));
        });

        Assert.Equal(["Current"], Names(seen));
        Assert.Equal(1, seen.Task!.Count);
        Assert.Equal(seen.List[0].Id, seen.Task.SubjectId);
    }

    [Fact]
    [Trait("AC", "AC-47.5")]
    public async Task A_task_filter_combines_with_the_status_and_site_filters()
    {
        var today = EmployeeSiteKit.NzToday();
        var (all, offboarding, atSite) = await factory.InEmptyDatabaseAsync(async db =>
        {
            var stays = await AddActiveEmployeeAsync(db, "Stays", today.AddDays(-2));
            await AddOffboardingEmployeeAsync(db, "Leaves", today.AddDays(5), today.AddDays(-2));
            await AddActiveEmployeeAsync(db, "Citizen");
            var site = AddSite(db, "Site A");
            await db.SaveChangesAsync();
            Assign(db, stays, site);
            await db.SaveChangesAsync();
            var handler = new ListEmployeesHandler(db, FakeMember.All, Protector);
            async Task<string[]> List(LifecycleStatus? status, Guid? siteId) =>
                [.. (await handler.HandleAsync(
                    new EmployeeListQuery { LifecycleStatus = status, SiteId = siteId, Task = EmployeeTask.VisaExpired },
                    CancellationToken.None)).Value.Items.Select(row => row.FullName)];
            return (await List(null, null), await List(LifecycleStatus.OffboardingInProgress, null), await List(null, site.Id));
        });

        Assert.Equal(["Leaves", "Stays"], all);
        Assert.Equal(["Leaves"], offboarding);
        Assert.Equal(["Stays"], atSite);
    }
}
