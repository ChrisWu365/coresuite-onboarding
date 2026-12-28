using System.Text.RegularExpressions;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Activity;
using CoreSuite.Modules.Hr.Features.Dashboard.AttentionCounts;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.DashboardSeed;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Slice 31, AC-31.10: the dashboard shows only what the member may read. Only the three system roles exist and each reads every
/// area, so the trimming itself is tested at handler level with a member that lacks exactly one read permission; the API test
/// then checks the real roles.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public partial class DashboardPermissionTests(ApiFactory factory)
{
    // One instance for the class: every distinct interceptor makes EF build another service provider (20 per process).
    private static readonly CommandSpy Spy = new();

    private sealed record Snapshot(DashboardOverviewResponse Overview, AttentionCountsResponse Counts, IReadOnlyList<ActivityItem> Activity, string Sql);

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static DateTimeOffset Ago(int days) => Now.AddDays(-days);

    /// <summary>The area each readable permission opens, and the tables only that area's part of the dashboard reads.</summary>
    private static readonly (PermissionKey Missing, string Table)[] Cases =
    [
        (PermissionKey.CandidatesRead, "hs_inductions"),
        (PermissionKey.EmployeesRead, string.Empty),
        (PermissionKey.SitesRead, "sites"),
        (PermissionKey.ContractsRead, "contracts"),
        (PermissionKey.HsRead, "hs_acknowledgements"),
        (PermissionKey.EmailsRead, "email_outbox"),
        (PermissionKey.ContractTemplatesRead, string.Empty),
    ];

    private static async Task SeedEveryAreaAsync(HrDbContext db)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        AddCandidate(db, "Link-expired", CandidateStatus.Invited, Ago(12));
        AddCandidate(db, "To-review", CandidateStatus.PendingReview, Ago(3), Ago(3));
        await AddActiveEmployeeAsync(db, "Visa-lapsed", today.AddDays(-10));
        var assigned = await AddActiveEmployeeAsync(db, "Assigned");
        await AddOffboardingEmployeeAsync(db, "Leaver", today.AddDays(10));
        var site = AddSite(db, "Site A");
        await db.SaveChangesAsync();
        Assign(db, assigned, site);
        AddFailedEmail(db, assigned.Id, Ago(1));
        await AddSentContractAsync(db, assigned, Ago(2));
        var hs = await AddHsDocumentAsync(db, "Fire safety");
        await db.SaveChangesAsync();
        AddHsPending(db, assigned, hs, 1, Ago(1));
        var types = new[]
        {
            AuditLog.CandidateEntity, AuditLog.EmployeeEntity, AuditLog.ContractEntity, AuditLog.HsDocumentEntity,
            AuditLog.EmailTemplateEntity, AuditLog.ContractTemplateEntity,
        };
        db.AuditLogs.AddRange(types.SelectMany((type, i) => Enumerable.Range(1, 2).Select(n =>
            new AuditLog(type, Guid.NewGuid(), "Probe", null, null, null, "actor", Now.AddMinutes(-(i * 2) - n)))));
        await db.SaveChangesAsync();
    }

    private static async Task<Snapshot> ReadAsync(HrDbContext db, ICurrentMember member)
    {
        Spy.Clear();
        var overview = await new DashboardOverviewHandler(db, member).HandleAsync(CancellationToken.None);
        var counts = await new AttentionCountsHandler(db, member).HandleAsync(CancellationToken.None);
        var activity = await new RecentActivityHandler(db, member).HandleAsync(CancellationToken.None);
        return new Snapshot(overview, counts, activity, string.Join('\n', Spy.Commands));
    }

    private async Task<(Snapshot All, Dictionary<PermissionKey, Snapshot> Without)> RunAsync() =>
        await factory.InEmptyDatabaseAsync(Spy, async db =>
        {
            await SeedEveryAreaAsync(db);
            var without = new Dictionary<PermissionKey, Snapshot>();
            foreach (var (missing, _) in Cases)
            {
                without[missing] = await ReadAsync(db, FakeMember.AllExcept(missing));
            }

            return (await ReadAsync(db, FakeMember.All), without);
        });

    [GeneratedRegex(@"hr\.(\w+)")]
    private static partial Regex TableName();

    private static HashSet<string> TablesIn(string sql) => [.. TableName().Matches(sql).Select(match => match.Groups[1].Value)];

    [Fact]
    [Trait("AC", "AC-31.10")]
    public async Task A_member_who_cannot_read_an_area_gets_null_counts_no_rows_and_no_query_for_it()
    {
        var (all, without) = await RunAsync();

        // The baseline, so a trimmed answer is compared with real data of every area.
        Assert.Equal(new WorkforceSummary(2, 1, 2, all.Overview.Workforce.OnboardingFirstStart, all.Overview.Workforce.OnboardingLastStart, 1, "Leaver", all.Overview.Workforce.NextOffboardingDate, 1), all.Overview.Workforce);
        Assert.Equal([DashboardTaskKind.LinkExpired, DashboardTaskKind.ToReview], all.Overview.Onboarding.Select(task => task.Kind));
        Assert.Equal(
            [DashboardTaskKind.VisaExpired, DashboardTaskKind.EmailFailed, DashboardTaskKind.ContractsAwaitingSignature, DashboardTaskKind.HsOutstanding],
            all.Overview.Compliance.Select(task => task.Kind));
        Assert.Equal(["Site A"], all.Overview.Sites.Select(site => site.SiteName));
        Assert.Equal(["Visa-lapsed"], all.Overview.Unassigned.Select(person => person.FullName));
        // AC-47.3 and AC-47.12: the badge counts the candidate to review and the one with an expired link.
        Assert.Equal(new AttentionCountsResponse(2, 1), all.Counts);
        Assert.Equal(5, all.Activity.Count);

        foreach (var (missing, table) in Cases)
        {
            var got = without[missing];
            var expectedWorkforce = missing switch
            {
                PermissionKey.CandidatesRead => all.Overview.Workforce with { Onboarding = null, OnboardingFirstStart = null, OnboardingLastStart = null },
                PermissionKey.EmployeesRead => all.Overview.Workforce with { Active = null, Offboarding = null, NextOffboardingName = null, NextOffboardingDate = null, NotAssigned = null },
                PermissionKey.SitesRead => all.Overview.Workforce with { ActiveSites = null },
                _ => all.Overview.Workforce,
            };
            Assert.Equal(expectedWorkforce, got.Overview.Workforce);

            var dropped = missing switch
            {
                PermissionKey.EmployeesRead => DashboardTaskKind.VisaExpired,
                PermissionKey.EmailsRead => DashboardTaskKind.EmailFailed,
                PermissionKey.ContractsRead => DashboardTaskKind.ContractsAwaitingSignature,
                PermissionKey.HsRead => DashboardTaskKind.HsOutstanding,
                _ => (DashboardTaskKind?)null,
            };
            Assert.Equal(all.Overview.Compliance.Select(task => task.Kind).Where(kind => kind != dropped), got.Overview.Compliance.Select(task => task.Kind));
            Assert.Equal(missing == PermissionKey.CandidatesRead ? [] : all.Overview.Onboarding.Select(task => task.Kind), got.Overview.Onboarding.Select(task => task.Kind));
            Assert.Equal(missing == PermissionKey.SitesRead ? 0 : all.Overview.Sites.Count, got.Overview.Sites.Count);
            Assert.Equal(missing == PermissionKey.EmployeesRead ? 0 : all.Overview.Unassigned.Count, got.Overview.Unassigned.Count);
            Assert.Equal(missing == PermissionKey.CandidatesRead ? null : all.Counts.CandidatesNeedingYou, got.Counts.CandidatesNeedingYou);
            Assert.Equal(missing == PermissionKey.EmailsRead ? null : all.Counts.FailedEmails, got.Counts.FailedEmails);

            // Rows of a record kind the member cannot read are left out, and the feed still fills up to five from the others.
            var hiddenType = missing switch
            {
                PermissionKey.CandidatesRead => AuditLog.CandidateEntity,
                PermissionKey.EmployeesRead => AuditLog.EmployeeEntity,
                PermissionKey.ContractsRead => AuditLog.ContractEntity,
                PermissionKey.HsRead => AuditLog.HsDocumentEntity,
                PermissionKey.EmailsRead => AuditLog.EmailTemplateEntity,
                PermissionKey.ContractTemplatesRead => AuditLog.ContractTemplateEntity,
                _ => null,
            };
            Assert.Equal(5, got.Activity.Count);
            Assert.DoesNotContain(got.Activity, row => row.EntityType == hiddenType);

            // No query runs for the area: its own tables are never named (the baseline run proves they are named otherwise).
            if (table.Length > 0)
            {
                Assert.Contains(table, TablesIn(all.Sql));
                Assert.DoesNotContain(table, TablesIn(got.Sql));
            }
        }
    }

    [Fact]
    [Trait("AC", "AC-31.10")]
    public async Task A_member_with_no_read_permission_at_all_gets_an_empty_dashboard_without_a_query()
    {
        var snapshot = await factory.InEmptyDatabaseAsync(Spy, async db =>
        {
            await SeedEveryAreaAsync(db);
            return await ReadAsync(db, new FakeMember([]));
        });

        Assert.Equal(new WorkforceSummary(null, null, null, null, null, null, null, null, null), snapshot.Overview.Workforce);
        Assert.Empty(snapshot.Overview.Onboarding);
        Assert.Empty(snapshot.Overview.Compliance);
        Assert.Empty(snapshot.Overview.Sites);
        Assert.Empty(snapshot.Overview.Unassigned);
        Assert.Equal(new AttentionCountsResponse(null, null), snapshot.Counts);
        Assert.Empty(snapshot.Activity);
        Assert.Empty(snapshot.Sql);
    }

    [Theory]
    [InlineData(SystemRole.Member)]
    [InlineData(SystemRole.Admin)]
    [InlineData(SystemRole.Owner)]
    [Trait("AC", "AC-31.10")]
    [Trait("AC", "AC-31.5")]
    public async Task Every_system_role_reads_the_dashboard_through_the_api_with_every_count_filled_in(SystemRole role)
    {
        var tenant = await factory.CreateTenantAsync();
        using var client = await factory.SignInAsync(await factory.CreateMemberAsync(tenant, role), tenant);

        var overview = await DashboardKit.OverviewAsync(client);
        var counts = await DashboardKit.AttentionCountsAsync(client);
        await DashboardKit.ActivityAsync(client);

        var workforce = overview.Workforce;
        Assert.All(new[] { workforce.Active, workforce.ActiveSites, workforce.Onboarding, workforce.Offboarding, workforce.NotAssigned, counts.CandidatesNeedingYou, counts.FailedEmails }, count => Assert.NotNull(count));
    }
}
