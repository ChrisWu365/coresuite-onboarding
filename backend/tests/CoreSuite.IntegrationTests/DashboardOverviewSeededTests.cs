using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.DashboardSeed;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The overview built from exact data in a fresh database (the shared one holds rows of every other test, so names, order and
/// zero counts cannot be asserted there).
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DashboardOverviewSeededTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static DateTimeOffset Ago(int days) => Now.AddDays(-days);

    private Task<DashboardOverviewResponse> OverviewAsync(Func<CoreSuite.Modules.Hr.HrDbContext, Task> seed) =>
        factory.InEmptyDatabaseAsync(async db =>
        {
            await seed(db);
            await db.SaveChangesAsync();
            return await new DashboardOverviewHandler(db, FakeMember.All).HandleAsync(CancellationToken.None);
        });

    [Fact]
    [Trait("AC", "AC-23.13")]
    [Trait("AC", "AC-23.5")]
    [Trait("AC", "AC-23.1")]
    public async Task With_no_data_every_count_is_zero_and_every_list_is_empty()
    {
        var overview = await OverviewAsync(_ => Task.CompletedTask);

        Assert.Equal(new WorkforceSummary(0, 0, 0, null, null, 0, null, null, 0), overview.Workforce);
        Assert.Empty(overview.Onboarding);
        Assert.Empty(overview.Compliance);
        Assert.Empty(overview.Sites);
        Assert.Empty(overview.Unassigned);
    }

    [Fact]
    [Trait("AC", "AC-23.3")]
    [Trait("AC", "AC-23.5")]
    [Trait("AC", "AC-23.6")]
    [Trait("AC", "AC-23.1")]
    [Trait("AC", "AC-06.13")]
    [Trait("AC", "AC-13.20")]
    [Trait("AC", "AC-17.1")]
    public async Task Onboarding_tasks_count_the_right_candidates_name_the_oldest_three_and_come_overdue_first()
    {
        var starts = (First: new DateOnly(2027, 1, 15), Last: new DateOnly(2027, 1, 16));
        var overview = await OverviewAsync(db =>
        {
            // Expired links: four Invited, one ContractReady and one ContractSigned (the machine allows a resend there; the agreement step issued a new link
            // seven days after the submission, so its link expired 4.5 days ago); the oldest expiry first.
            AddCandidate(db, "Link-12", CandidateStatus.Invited, Ago(12), startDate: starts.First);
            AddCandidate(db, "Link-11", CandidateStatus.Invited, Ago(11));
            AddCandidate(db, "Link-10", CandidateStatus.Invited, Ago(10));
            AddCandidate(db, "Link-9", CandidateStatus.Invited, Ago(9));
            AddCandidate(db, "Ready-13", CandidateStatus.ContractReady, Ago(13), Now.AddDays(-11).AddHours(-12));
            // Not link tasks: a valid link, an expired link where no resend exists, a rejected candidate.
            AddCandidate(db, "Valid-link", CandidateStatus.Invited, Ago(1));
            AddCandidate(db, "Review-expired", CandidateStatus.PendingReview, Ago(10), Ago(9));
            AddCandidate(db, "Rejected-one", CandidateStatus.Closed, Ago(10), Ago(9));
            // To review: oldest submission first, not the oldest id.
            AddCandidate(db, "Review-3", CandidateStatus.PendingReview, Ago(3), Ago(3), starts.Last);
            AddCandidate(db, "Review-5", CandidateStatus.PendingReview, Ago(5), Ago(5));
            AddCandidate(db, "Signed-only", CandidateStatus.ContractSigned, Ago(1));
            // A signed candidate still needs the link to finish the induction, so an expired one counts (the machine allows a resend).
            AddCandidate(db, "Signed-expired", CandidateStatus.ContractSigned, Ago(8));
            AddCandidate(db, "Ready-to-go", CandidateStatus.ReadyForActivation, Ago(1));
            return Task.CompletedTask;
        });

        Assert.Equal([DashboardTaskKind.LinkExpired, DashboardTaskKind.ToReview, DashboardTaskKind.ReadyToActivate], overview.Onboarding.Select(task => task.Kind));
        var link = overview.Onboarding[0];
        Assert.True(link.Overdue);
        Assert.Equal(6, link.Count);
        Assert.Equal(["Link-12", "Ready-13", "Link-11"], link.Names);
        Assert.Null(link.SubjectId);
        Assert.InRange(Math.Abs((link.Since!.Value - Ago(5)).TotalSeconds), 0, 5);
        var review = overview.Onboarding[1];
        Assert.False(review.Overdue);
        Assert.Equal(3, review.Count);
        Assert.Equal(["Review-expired", "Review-5", "Review-3"], review.Names);
        Assert.InRange(Math.Abs((review.Since!.Value - Ago(9)).TotalSeconds), 0, 5);
        var readyTask = overview.Onboarding[2];
        Assert.Equal(1, readyTask.Count);
        Assert.Equal(["Ready-to-go"], readyTask.Names);
        Assert.Empty(overview.Compliance);
        // Onboarding tile: Invited up to ReadyForActivation, not the rejected one; start dates span the nearest to the latest.
        Assert.Equal(12, overview.Workforce.Onboarding);
        Assert.Equal(starts.First, overview.Workforce.OnboardingFirstStart);
        Assert.Equal(starts.Last, overview.Workforce.OnboardingLastStart);
    }

    [Fact]
    [Trait("AC", "AC-23.3")]
    [Trait("AC", "AC-17.1")]
    public async Task A_single_link_task_carries_the_candidate_and_ready_candidates_are_named_oldest_induction_first()
    {
        Guid lonely = Guid.Empty;
        var overview = await OverviewAsync(async db =>
        {
            lonely = AddCandidate(db, "Only-expired", CandidateStatus.Invited, Ago(9)).Id;
            // Placed by the last change when no induction row exists (legacy rows). The audit interceptor stamps both rows
            // with the same save time, and v7 ids made in one millisecond do not order, so the last changes are set apart
            // after the save; the newer one is created first, so creation order cannot give the expected order by chance.
            var second = AddCandidate(db, "Second-ready", CandidateStatus.ReadyForActivation, Ago(2)).Id;
            var first = AddCandidate(db, "First-ready", CandidateStatus.ReadyForActivation, Ago(2)).Id;
            await db.SaveChangesAsync();
            await db.Candidates.Where(candidate => candidate.Id == first)
                .ExecuteUpdateAsync(set => set.SetProperty(candidate => candidate.UpdatedAt, Ago(3)));
            await db.Candidates.Where(candidate => candidate.Id == second)
                .ExecuteUpdateAsync(set => set.SetProperty(candidate => candidate.UpdatedAt, Ago(2)));
        });

        var link = Assert.Single(overview.Onboarding, task => task.Kind == DashboardTaskKind.LinkExpired);
        Assert.Equal(lonely, link.SubjectId);
        var ready = Assert.Single(overview.Onboarding, task => task.Kind == DashboardTaskKind.ReadyToActivate);
        Assert.Equal(["First-ready", "Second-ready"], ready.Names);
        Assert.Null(ready.SubjectId);
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    [Trait("AC", "AC-23.5")]
    [Trait("AC", "AC-23.6")]
    [Trait("AC", "AC-23.1")]
    public async Task Compliance_tasks_cover_expired_visas_and_failed_emails_overdue_first()
    {
        var today = EmployeeSiteKit.NzToday();
        var overview = await OverviewAsync(async db =>
        {
            await AddActiveEmployeeAsync(db, "Visa-5", today.AddDays(-5));
            await AddActiveEmployeeAsync(db, "Visa-3", today.AddDays(-3));
            await AddActiveEmployeeAsync(db, "Visa-9", today.AddDays(-9));
            await AddOffboardingEmployeeAsync(db, "Visa-7-leaving", today.AddDays(10), today.AddDays(-7));
            // Expiry today is still valid; it and one within 90 days are warned about, not counted as expired (slice 56).
            await AddActiveEmployeeAsync(db, "Visa-today", today);
            await AddActiveEmployeeAsync(db, "Visa-later", today.AddDays(30));
            await AddActiveEmployeeAsync(db, "No-visa");
            var failed = await AddActiveEmployeeAsync(db, "Mail-target");
            AddFailedEmail(db, failed.Id, Ago(2));
        });

        var kinds = overview.Compliance.Select(task => task.Kind).ToList();
        Assert.Equal([DashboardTaskKind.VisaExpired, DashboardTaskKind.EmailFailed, DashboardTaskKind.VisaExpiresSoon], kinds);
        Assert.Equal([true, true, false], overview.Compliance.Select(task => task.Overdue));
        Assert.Equal((2, "Visa-today"), (overview.Compliance[2].Count, overview.Compliance[2].Names[0]));
        var visa = overview.Compliance[0];
        Assert.Equal(4, visa.Count);
        Assert.Equal(3, visa.Names.Count);
        Assert.Equal("Visa-9", visa.Names[0]);
        Assert.Null(visa.Detail);
        var email = overview.Compliance[1];
        Assert.Equal((1, "Mail-target", "HsLink"), (email.Count, Assert.Single(email.Names), email.Detail));
        Assert.Empty(overview.Onboarding);
        Assert.Equal(7, overview.Workforce.Active);
        Assert.Equal(1, overview.Workforce.Offboarding);
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    [Trait("AC", "AC-41.7")]
    public async Task One_expired_visa_names_the_employee_and_no_longer_states_the_date()
    {
        var expiry = EmployeeSiteKit.NzToday().AddDays(-4);
        Guid id = Guid.Empty;
        var overview = await OverviewAsync(async db =>
        {
            id = (await AddActiveEmployeeAsync(db, "Solo-visa", expiry)).Id;
        });

        var task = Assert.Single(overview.Compliance);
        Assert.Equal((DashboardTaskKind.VisaExpired, id, (string?)null), (task.Kind, task.SubjectId, task.Detail));
    }

    [Fact]
    [Trait("AC", "AC-23.1")]
    [Trait("AC", "AC-23.8")]
    [Trait("AC", "AC-06.15")]
    public async Task Sites_are_counted_by_active_assignments_of_active_employees_ordered_by_headcount_then_name()
    {
        var today = EmployeeSiteKit.NzToday();
        var overview = await OverviewAsync(async db =>
        {
            var (zed, alpha, beta) = (AddSite(db, "Zed"), AddSite(db, "Alpha"), AddSite(db, "Beta"));
            AddSite(db, "Empty");
            var hidden = AddSite(db, "Hidden");
            var (one, two, three) = (await AddActiveEmployeeAsync(db, "One"), await AddActiveEmployeeAsync(db, "Two"), await AddActiveEmployeeAsync(db, "Three"));
            var leaving = await AddOffboardingEmployeeAsync(db, "Leaving", today.AddDays(5));
            var leaver = await AddActiveEmployeeAsync(db, "Leaver");
            Assign(db, one, zed);
            Assign(db, two, zed);
            Assign(db, three, alpha);
            Assign(db, leaving, beta);
            Assign(db, leaver, beta);
            Assign(db, one, hidden);
            hidden.Deactivate();
            await AddActiveEmployeeAsync(db, "Zoe-unassigned");
            await AddActiveEmployeeAsync(db, "Abe-unassigned");
            var ended = db.EmployeeSites.Local.Single(row => row.EmployeeId == leaver.Id);
            ended.End(new DateOnly(2025, 4, 1), new DateOnly(2025, 4, 2));
        });

        Assert.Equal(
            [("Zed", 2), ("Alpha", 1), ("Beta", 0), ("Empty", 0)],
            overview.Sites.Select(site => (site.SiteName, site.Headcount)));
        Assert.Equal(["Abe-unassigned", "Leaver", "Zoe-unassigned"], overview.Unassigned.Select(person => person.FullName));
        Assert.Equal(2, overview.Workforce.ActiveSites);
        Assert.Equal(3, overview.Workforce.NotAssigned);
        Assert.Equal(overview.Unassigned.Count, overview.Workforce.NotAssigned);
        Assert.Equal(6, overview.Workforce.Active);
        Assert.Equal(("Leaving", today.AddDays(5)), (overview.Workforce.NextOffboardingName, overview.Workforce.NextOffboardingDate));
    }
}
