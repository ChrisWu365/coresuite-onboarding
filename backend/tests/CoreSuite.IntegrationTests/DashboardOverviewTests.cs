using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Outbox;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.DashboardKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The overview through the API on the shared database: other tests leave rows behind, so each test compares the counts
/// before and after its own change (exact names and order are in <see cref="DashboardOverviewSeededTests"/>).
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DashboardOverviewTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static int CountOf(DashboardOverviewResponse overview, DashboardTaskKind kind) =>
        overview.Onboarding.Concat(overview.Compliance).Where(task => task.Kind == kind).Sum(task => task.Count);

    [Fact]
    [Trait("AC", "AC-23.3")]
    public async Task The_task_kind_is_sent_by_name()
    {
        using var admin = await AdminAsync();
        await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);

        using var response = await admin.GetAsync(OverviewUrl);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("\"kind\":\"ToReview\"", body);
    }

    [Fact]
    [Trait("AC", "AC-23.3")]
    [Trait("AC", "AC-23.1")]
    [Trait("AC", "AC-06.13")]
    [Trait("AC", "AC-13.20")]
    public async Task Only_pending_review_candidates_are_to_review()
    {
        using var admin = await AdminAsync();
        var before = await OverviewAsync(admin);

        foreach (var status in new[] { CandidateStatus.Invited, CandidateStatus.ContractReady, CandidateStatus.ReadyForActivation, CandidateStatus.Rejected })
        {
            await factory.NewCandidateInAsync(admin, status);
        }

        var middle = await OverviewAsync(admin);
        await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        var after = await OverviewAsync(admin);

        Assert.Equal(CountOf(before, DashboardTaskKind.ToReview), CountOf(middle, DashboardTaskKind.ToReview));
        Assert.Equal(CountOf(middle, DashboardTaskKind.ToReview) + 1, CountOf(after, DashboardTaskKind.ToReview));
        Assert.Equal(before.Workforce.Onboarding + 3, middle.Workforce.Onboarding);
    }

    [Fact]
    [Trait("AC", "AC-23.3")]
    [Trait("AC", "AC-17.1")]
    [Trait("AC", "AC-17.14")]
    public async Task A_signed_induction_makes_a_candidate_ready_to_activate_until_activated()
    {
        using var admin = await AdminAsync();
        var before = CountOf(await OverviewAsync(admin), DashboardTaskKind.ReadyToActivate);

        var (first, _) = await factory.InductedAsync(admin);
        await factory.InductedAsync(admin);
        await factory.ContractSignedAsync(admin);
        var ready = await OverviewAsync(admin);
        await ActivateOkAsync(admin, first);
        var after = await OverviewAsync(admin);

        Assert.Equal(before + 2, CountOf(ready, DashboardTaskKind.ReadyToActivate));
        Assert.Equal(before + 1, CountOf(after, DashboardTaskKind.ReadyToActivate));
    }

    [Fact]
    [Trait("AC", "AC-23.1")]
    [Trait("AC", "AC-23.8")]
    public async Task Workforce_counts_follow_the_employees_and_the_legacy_onboarding_status_is_not_counted()
    {
        using var admin = await AdminAsync();
        var before = await OverviewAsync(admin);

        var active = await factory.NewActiveEmployeeAsync(admin);
        await factory.NewLegacyEmployeeAsync(admin);
        await factory.NewOffboardingEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        var middle = await OverviewAsync(admin);
        await AssignOkAsync(admin, active.Id, site.Id);
        var after = await OverviewAsync(admin);

        Assert.Equal(before.Workforce.Active + 1, middle.Workforce.Active);
        Assert.Equal(before.Workforce.Offboarding + 1, middle.Workforce.Offboarding);
        Assert.Equal(before.Workforce.NotAssigned + 1, middle.Workforce.NotAssigned);
        Assert.Contains(middle.Unassigned, person => person.Id == active.Id);
        Assert.Equal(middle.Workforce.NotAssigned, middle.Unassigned.Count);
        Assert.Equal(middle.Workforce.NotAssigned - 1, after.Workforce.NotAssigned);
        Assert.DoesNotContain(after.Unassigned, person => person.Id == active.Id);
        Assert.Equal(1, after.Sites.Single(row => row.SiteId == site.Id).Headcount);
        Assert.Equal(middle.Workforce.ActiveSites + 1, after.Workforce.ActiveSites);
        Assert.Equal(
            after.Sites.OrderByDescending(row => row.Headcount).ThenBy(row => row.SiteName, StringComparer.OrdinalIgnoreCase).Select(row => row.SiteId),
            after.Sites.Select(row => row.SiteId));
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    [Trait("AC", "AC-23.10")]
    public async Task Failed_emails_are_counted_and_sent_ones_are_not()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var before = CountOf(await OverviewAsync(admin), DashboardTaskKind.EmailFailed);

        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Sent, DateTimeOffset.UtcNow);
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow);
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);

        Assert.Equal(before + 1, CountOf(await OverviewAsync(admin), DashboardTaskKind.EmailFailed));
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    public async Task Only_sent_employment_contracts_inside_their_sign_by_date_await_signature()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var before = CountOf(await OverviewAsync(admin), DashboardTaskKind.ContractsAwaitingSignature);

        // A contract that is only ready to send is not awaiting signature.
        await CreateContractOkAsync(admin, employee.Id);
        var sent = await CreateContractOkAsync(admin, employee.Id);
        var signed = await CreateContractOkAsync(admin, employee.Id);
        var lapsed = await CreateContractOkAsync(admin, employee.Id);
        await factory.MoveToAsync(ContractStatus.Sent, sent.Id);
        await factory.MoveToAsync(ContractStatus.Signed, signed.Id);
        await factory.MoveToLapsedSentAsync(lapsed.Id);
        // An onboarding agreement waiting for a candidate is not an employment contract.
        await factory.NewCandidateInAsync(admin, CandidateStatus.ContractReady);
        var middle = CountOf(await OverviewAsync(admin), DashboardTaskKind.ContractsAwaitingSignature);

        Assert.Equal(before + 1, middle);
    }

    [Fact]
    [Trait("AC", "AC-23.4")]
    public async Task An_employee_counts_once_for_outstanding_health_and_safety_until_acknowledged_or_superseded()
    {
        using var admin = await AdminAsync();
        var (one, two) = (await factory.NewActiveEmployeeAsync(admin), await factory.NewActiveEmployeeAsync(admin));
        var legacy = await factory.NewLegacyEmployeeAsync(admin);
        var before = CountOf(await OverviewAsync(admin), DashboardTaskKind.HsOutstanding);

        var first = await CreateHsOkAsync(admin, $"Dashboard {Guid.NewGuid():N}");
        var second = await CreateHsOkAsync(admin, $"Dashboard {Guid.NewGuid():N}");
        await AssignHsOkAsync(admin, first.Id, one.Id, two.Id, legacy.Id);
        await AssignHsOkAsync(admin, second.Id, one.Id);
        var assigned = CountOf(await OverviewAsync(admin), DashboardTaskKind.HsOutstanding);
        await factory.AcknowledgeAsync((await factory.AcksOfAsync(first.Id, two.Id)).Single().Id);
        var acknowledged = CountOf(await OverviewAsync(admin), DashboardTaskKind.HsOutstanding);
        await PublishOkAsync(admin, second.Id);
        var superseded = CountOf(await OverviewAsync(admin), DashboardTaskKind.HsOutstanding);

        Assert.Equal(before + 2, assigned);
        Assert.Equal(before + 1, acknowledged);
        // Version 1 of the second document can no longer be acknowledged, so it is not a task; the first document still is.
        Assert.Equal(before + 1, superseded);
    }

    private static async Task<DashboardOverviewResponse> OverviewAsync(HttpClient admin) =>
        (await admin.GetFromJsonAsync<DashboardOverviewResponse>(OverviewUrl))!;
}
