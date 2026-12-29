using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployees;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.DashboardSeed;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 56: the two new tasks and their lists hold exactly the same people.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class ExpiryWarningTaskTests(ApiFactory factory)
{
    // One instance for the class: every distinct interceptor makes EF build another service provider.
    private static readonly CommandSpy Spy = new();

    private IFieldProtector Protector => factory.Services.GetRequiredService<IFieldProtector>();

    private static DateOnly Today => EmployeeSiteKit.NzToday();

    private sealed record Seen(IReadOnlyList<DashboardTask> Compliance, IReadOnlyList<EmployeeSummary> List, string? ListError);

    private Task<Seen> RunAsync(EmployeeTask task, Func<HrDbContext, Task> seed, FakeMember? member = null) =>
        factory.InEmptyDatabaseAsync(async db =>
        {
            await seed(db);
            await db.SaveChangesAsync();
            var overview = await new DashboardOverviewHandler(db, member ?? FakeMember.All).HandleAsync(CancellationToken.None);
            var list = await new ListEmployeesHandler(db, member ?? FakeMember.All, Protector)
                .HandleAsync(new EmployeeListQuery { Task = task }, CancellationToken.None);
            return new Seen(overview.Compliance, list.IsSuccess ? list.Value.Items : [], list.IsSuccess ? null : list.Error.Code);
        });

    private static void AddImported(HrDbContext db, string name) => db.Employees.Add(Employee.Import(
        name, $"{Guid.NewGuid():N}@example.com", "Cook",
        new EmployeeProfile(null, null, null, null, null, null, new DateOnly(2024, 1, 1)), Today));

    private static async Task SeedVisasAsync(HrDbContext db)
    {
        await AddActiveEmployeeAsync(db, "Day-90", Today.AddDays(90));
        await AddActiveEmployeeAsync(db, "Day-91", Today.AddDays(91));
        await AddActiveEmployeeAsync(db, "Today", Today);
        await AddActiveEmployeeAsync(db, "Yesterday", Today.AddDays(-1));
        await AddOffboardingEmployeeAsync(db, "Leaving-soon", Today.AddDays(5), Today.AddDays(30));
        var gone = await AddOffboardingEmployeeAsync(db, "Gone", Today.AddDays(-1), Today.AddDays(10));
        gone.CompleteOffboarding();
        await AddActiveEmployeeAsync(db, "Citizen");
    }

    [Fact]
    [Trait("AC", "AC-56.11")]
    [Trait("AC", "AC-56.12")]
    [Trait("AC", "AC-56.13")]
    public async Task The_expires_soon_task_and_list_hold_current_workers_from_today_to_day_90_soonest_first()
    {
        var seen = await RunAsync(EmployeeTask.VisaExpiresSoon, SeedVisasAsync);

        var soon = Assert.Single(seen.Compliance, task => task.Kind == DashboardTaskKind.VisaExpiresSoon);
        Assert.Equal((false, 3, (DateTimeOffset?)null, (string?)null), (soon.Overdue, soon.Count, soon.Since, soon.Detail));
        Assert.Equal(["Today", "Leaving-soon", "Day-90"], soon.Names);
        Assert.Equal(["Day-90", "Leaving-soon", "Today"], seen.List.Select(row => row.FullName).Order(StringComparer.Ordinal));
        Assert.Equal(["Yesterday"], Assert.Single(seen.Compliance, task => task.Kind == DashboardTaskKind.VisaExpired).Names);
    }

    [Fact]
    [Trait("AC", "AC-56.16")]
    [Trait("AC", "AC-56.17")]
    public async Task The_not_recorded_task_and_list_hold_current_workers_without_a_status_since_they_were_created()
    {
        var seen = await RunAsync(EmployeeTask.RightToWorkMissing, async db =>
        {
            AddImported(db, "Imported");
            await AddActiveEmployeeAsync(db, "Citizen");
        });

        var missing = Assert.Single(seen.Compliance);
        Assert.Equal((DashboardTaskKind.RightToWorkMissing, false, 1), (missing.Kind, missing.Overdue, missing.Count));
        Assert.Equal(["Imported"], missing.Names);
        Assert.NotNull(missing.SubjectId);
        Assert.InRange((DateTimeOffset.UtcNow - missing.Since!.Value).TotalMinutes, -1, 5);
        Assert.Equal(["Imported"], seen.List.Select(row => row.FullName));
    }

    [Fact]
    [Trait("AC", "AC-56.11")]
    [Trait("AC", "AC-56.16")]
    public async Task The_new_tasks_come_first_and_last_of_the_pending_ones()
    {
        var seen = await RunAsync(EmployeeTask.VisaExpiresSoon, async db =>
        {
            var soon = await AddActiveEmployeeAsync(db, "Soon", Today.AddDays(3));
            await AddActiveEmployeeAsync(db, "Lapsed", Today.AddDays(-3));
            await AddSentContractAsync(db, soon, DateTimeOffset.UtcNow.AddDays(-1));
            await AddHsDocumentAsync(db, "Fire safety");
            AddImported(db, "Imported");
        });

        Assert.Equal(
            [DashboardTaskKind.VisaExpired, DashboardTaskKind.VisaExpiresSoon, DashboardTaskKind.ContractsAwaitingSignature, DashboardTaskKind.RightToWorkMissing],
            seen.Compliance.Select(task => task.Kind).Where(kind => kind is not DashboardTaskKind.HsMissing));
        Assert.Equal(DashboardTaskKind.RightToWorkMissing, seen.Compliance[^1].Kind);
    }

    [Fact]
    [Trait("AC", "AC-56.15")]
    [Trait("AC", "AC-56.16")]
    public async Task Without_sensitive_data_read_only_the_not_recorded_task_is_there()
    {
        var seen = await RunAsync(EmployeeTask.VisaExpiresSoon, async db =>
        {
            await AddActiveEmployeeAsync(db, "Soon", Today.AddDays(3));
            AddImported(db, "Imported");
        }, FakeMember.AllExcept(PermissionKey.SensitiveDataRead));

        Assert.Equal(
            [DashboardTaskKind.RightToWorkMissing],
            seen.Compliance.Select(task => task.Kind).Where(kind => kind is not DashboardTaskKind.HsMissing));
        Assert.Equal("permission_denied", seen.ListError);
    }

    [Fact]
    [Trait("AC", "AC-56.19")]
    public async Task One_dashboard_load_reads_the_people_with_a_visa_date_once()
    {
        var sql = await factory.InEmptyDatabaseAsync(
            Spy,
            async db =>
            {
                await AddActiveEmployeeAsync(db, "Soon", Today.AddDays(3));
                await AddActiveEmployeeAsync(db, "Lapsed", Today.AddDays(-3));
                Spy.Clear();
                await new DashboardOverviewHandler(db, FakeMember.All).HandleAsync(CancellationToken.None);
                return Spy.Commands;
            });

        Assert.Single(sql, command => command.Contains("visa_expiry_date IS NOT NULL", StringComparison.Ordinal));
    }
}
