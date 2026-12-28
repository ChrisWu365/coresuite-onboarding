using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using static CoreSuite.IntegrationTests.DashboardSeed;

namespace CoreSuite.IntegrationTests;

/// <summary>Contract and H&amp;S task rows built from exact data in a fresh database (names, order, oldest time and sub-line).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DashboardComplianceSeededTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static DateTimeOffset Ago(int days) => Now.AddDays(-days);

    private Task<DashboardTask?> TaskAsync(DashboardTaskKind kind, Func<HrDbContext, Task> seed) =>
        factory.InEmptyDatabaseAsync(async db =>
        {
            await seed(db);
            await db.SaveChangesAsync();
            var overview = await new DashboardOverviewHandler(db, FakeMember.All).HandleAsync(CancellationToken.None);
            return overview.Compliance.SingleOrDefault(task => task.Kind == kind);
        });

    [Fact]
    [Trait("AC", "AC-46.30")]
    public async Task One_passed_last_day_links_to_that_person()
    {
        var id = Guid.Empty;
        var task = await TaskAsync(DashboardTaskKind.LastDayPassed, async db =>
        {
            var ann = await AddActiveEmployeeAsync(db, "Ann");
            var today = EmployeeSiteKit.NzToday();
            ann.StartOffboarding(today.AddDays(-1), null, today);
            id = ann.Id;
        });

        Assert.NotNull(task);
        Assert.True(task.Overdue);
        Assert.Equal(1, task.Count);
        Assert.Equal(id, task.SubjectId);
        // Waiting since the last day itself (midnight UTC of that New Zealand calendar date).
        Assert.Equal(new DateTimeOffset(EmployeeSiteKit.NzToday().AddDays(-1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), task.Since);
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    [Trait("AC", "AC-23.5")]
    [Trait("AC", "AC-23.6")]
    public async Task Contracts_awaiting_signature_name_the_oldest_three_and_skip_lapsed_and_unsent_ones()
    {
        var yesterday = EmployeeSiteKit.NzToday().AddDays(-1);
        var task = await TaskAsync(DashboardTaskKind.ContractsAwaitingSignature, async db =>
        {
            var (ann, bob, cy, eve, dee) = (
                await AddActiveEmployeeAsync(db, "Ann"), await AddActiveEmployeeAsync(db, "Bob"), await AddActiveEmployeeAsync(db, "Cy"),
                await AddActiveEmployeeAsync(db, "Eve"), await AddActiveEmployeeAsync(db, "Dee"));
            await AddSentContractAsync(db, bob, Ago(5));
            await AddSentContractAsync(db, ann, Ago(9));
            await AddSentContractAsync(db, eve, Ago(1));
            await AddSentContractAsync(db, cy, Ago(2), EmployeeSiteKit.NzToday().AddDays(30));
            // Sent longest ago but past its sign-by date: it is no longer awaiting a signature.
            await AddSentContractAsync(db, dee, Ago(20).AddDays(-1), yesterday);
        });

        Assert.NotNull(task);
        Assert.False(task.Overdue);
        Assert.Equal(4, task.Count);
        Assert.Equal(["Ann", "Bob", "Cy"], task.Names);
        Assert.Null(task.SubjectId);
        Assert.InRange(Math.Abs((task.Since!.Value - Ago(9)).TotalSeconds), 0, 5);
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    [Trait("AC", "AC-23.6")]
    public async Task Outstanding_health_and_safety_names_the_oldest_employees_and_the_one_document_version()
    {
        var task = await TaskAsync(DashboardTaskKind.HsOutstanding, async db =>
        {
            var fire = await AddHsDocumentAsync(db, "Fire safety");
            AddHsPending(db, await AddActiveEmployeeAsync(db, "Zoe"), fire, 1, Ago(2));
            AddHsPending(db, await AddActiveEmployeeAsync(db, "Ann"), fire, 1, Ago(6));
            AddHsPending(db, await AddActiveEmployeeAsync(db, "Bob"), fire, 1, Ago(4));
            AddHsPending(db, await AddActiveEmployeeAsync(db, "Cy"), fire, 1, Ago(1));
        });

        Assert.NotNull(task);
        Assert.Equal(4, task.Count);
        Assert.Equal(["Ann", "Bob", "Zoe"], task.Names);
        Assert.InRange(Math.Abs((task.Since!.Value - Ago(6)).TotalSeconds), 0, 5);
        Assert.Equal("Fire safety v1", task.Detail);
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    public async Task Outstanding_health_and_safety_names_no_document_when_several_are_pending_and_counts_an_employee_once()
    {
        var task = await TaskAsync(DashboardTaskKind.HsOutstanding, async db =>
        {
            var (fire, evacuation) = (await AddHsDocumentAsync(db, "Fire safety"), await AddHsDocumentAsync(db, "Evacuation"));
            var both = await AddActiveEmployeeAsync(db, "Both");
            AddHsPending(db, both, fire, 1, Ago(3));
            AddHsPending(db, both, evacuation, 1, Ago(5));
            AddHsPending(db, await AddActiveEmployeeAsync(db, "Only-fire"), fire, 1, Ago(1));
        });

        Assert.NotNull(task);
        Assert.Equal(2, task.Count);
        Assert.Equal(["Both", "Only-fire"], task.Names);
        Assert.InRange(Math.Abs((task.Since!.Value - Ago(5)).TotalSeconds), 0, 5);
        Assert.Null(task.Detail);
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    public async Task A_pending_row_of_a_replaced_version_is_neither_counted_nor_named()
    {
        var task = await TaskAsync(DashboardTaskKind.HsOutstanding, async db =>
        {
            var fire = await AddHsDocumentAsync(db, "Fire safety");
            AddHsPending(db, await AddActiveEmployeeAsync(db, "Old-version"), fire, 1, Ago(9));
            await PublishHsVersionAsync(db, fire);
            AddHsPending(db, await AddActiveEmployeeAsync(db, "New-version"), fire, 2, Ago(1));
        });

        Assert.NotNull(task);
        Assert.Equal(1, task.Count);
        Assert.Equal(["New-version"], task.Names);
        Assert.Equal("Fire safety v2", task.Detail);
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    [Trait("AC", "AC-23.6")]
    public async Task Failed_emails_count_every_job_and_name_the_oldest_three_with_the_kind()
    {
        var task = await TaskAsync(DashboardTaskKind.EmailFailed, async db =>
        {
            foreach (var (name, age) in new[] { ("Ann", 8), ("Bob", 6), ("Cy", 4), ("Dee", 2) })
            {
                AddFailedEmail(db, (await AddActiveEmployeeAsync(db, name)).Id, Ago(age));
            }
        });

        Assert.NotNull(task);
        Assert.Equal(4, task.Count);
        Assert.Equal(["Ann", "Bob", "Cy"], task.Names);
        Assert.Null(task.SubjectId);
        Assert.InRange(Math.Abs((task.Since!.Value - Ago(8)).TotalSeconds), 0, 5);
        Assert.Equal("HsLink", task.Detail);
    }
}
