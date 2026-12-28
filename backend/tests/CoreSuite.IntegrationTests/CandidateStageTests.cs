using CoreSuite.SharedKernel;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.AttentionCounts;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.DashboardSeed;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 47: whose move it is, one rule for the list, the expired-link task and the sidebar badge.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class CandidateStageTests(ApiFactory factory)
{
    private static readonly CandidateStatus[] Stored = [.. Enum.GetValues<CandidateStatus>().Except([CandidateStatus.Draft])];

    private IFieldProtector Protector => factory.Services.GetRequiredService<IFieldProtector>();

    private sealed record Seen(IReadOnlyList<CandidateSummary> List, int? Badge, DashboardOverviewResponse Overview);

    private Task<Seen> RunAsync(Func<HrDbContext, Task> seed) =>
        factory.InEmptyDatabaseAsync(async db =>
        {
            await seed(db);
            await db.SaveChangesAsync();
            return new Seen(
                (await new ListCandidatesHandler(db, Protector).HandleAsync(new CandidateListQuery(), CancellationToken.None)).Value.Items,
                (await new AttentionCountsHandler(db, FakeMember.All).HandleAsync(CancellationToken.None)).CandidatesNeedingYou,
                await new DashboardOverviewHandler(db, FakeMember.All).HandleAsync(CancellationToken.None));
        });

    /// <summary>Every stored status twice: with a live link and with one that expired an hour ago.</summary>
    private static async Task SeedEveryStatusAsync(HrDbContext db)
    {
        foreach (var status in Stored)
        {
            foreach (var expired in new[] { false, true })
            {
                var id = AddCandidate(db, $"{status}|{expired}", status, DateTimeOffset.UtcNow.AddDays(-1)).Id;
                if (status == CandidateStatus.Active)
                {
                    // Activation creates an employee; the stage reads the status alone, so it is set in the table.
                    continue;
                }

                await db.SaveChangesAsync();
                var expiry = DateTimeOffset.UtcNow.AddHours(expired ? -1 : 24);
                await db.Candidates.Where(row => row.Id == id).ExecuteUpdateAsync(set => set.SetProperty(row => row.TokenExpiresAt, expiry));
            }
        }

        db.ChangeTracker.Clear();
    }

    private static CandidateStage Expected(CandidateStatus status, bool expired) => status switch
    {
        CandidateStatus.Active or CandidateStatus.Closed => CandidateStage.Finished,
        CandidateStatus.PendingReview or CandidateStatus.ReadyForActivation => CandidateStage.NeedsYou,
        _ when expired && Candidate.StatusesAllowingLinkResend.Contains(status) => CandidateStage.NeedsYou,
        _ => CandidateStage.WaitingOnCandidate,
    };

    [Fact]
    [Trait("AC", "AC-47.11")]
    [Trait("AC", "AC-47.12")]
    [Trait("AC", "AC-47.13")]
    public async Task Every_status_with_and_without_an_expired_link_has_one_stage_and_the_badge_counts_needs_you()
    {
        var seen = await RunAsync(SeedEveryStatusAsync);

        foreach (var row in seen.List.Where(row => row.Status != CandidateStatus.Active))
        {
            var expired = row.FullName.EndsWith("|True", StringComparison.Ordinal);
            Assert.Equal((row.FullName, Expected(row.Status, expired)), (row.FullName, row.Stage));
            Assert.Equal((row.FullName, expired && Candidate.StatusesAllowingLinkResend.Contains(row.Status)), (row.FullName, row.LinkExpired));
        }

        Assert.Equal(seen.List.Count(row => row.Stage == CandidateStage.NeedsYou), seen.Badge);
        // The dashboard's expired-link count is the list's linkExpired rows, and the onboarding tile is everyone not finished.
        Assert.Equal(seen.List.Count(row => row.LinkExpired), seen.Overview.Onboarding.Single(task => task.Kind == DashboardTaskKind.LinkExpired).Count);
        Assert.Equal(seen.List.Count(row => row.Stage != CandidateStage.Finished), seen.Overview.Workforce.Onboarding);
    }

    [Theory]
    [InlineData(CandidateStatus.PendingReview, DashboardTaskKind.ToReview)]
    [InlineData(CandidateStatus.ReadyForActivation, DashboardTaskKind.ReadyToActivate)]
    [Trait("AC", "AC-47.4")]
    public async Task A_single_candidate_task_carries_the_candidate(CandidateStatus status, DashboardTaskKind kind)
    {
        var id = Guid.Empty;
        var seen = await RunAsync(db =>
        {
            id = AddCandidate(db, "Only", status, DateTimeOffset.UtcNow.AddDays(-1)).Id;
            return Task.CompletedTask;
        });

        Assert.Equal(id, seen.Overview.Onboarding.Single(task => task.Kind == kind).SubjectId);
    }

    [Fact]
    [Trait("AC", "AC-47.9")]
    public async Task A_single_failed_email_never_carries_a_subject()
    {
        var seen = await RunAsync(async db => AddFailedEmail(db, (await AddActiveEmployeeAsync(db, "Ann")).Id, DateTimeOffset.UtcNow));

        Assert.Null(seen.Overview.Compliance.Single(task => task.Kind == DashboardTaskKind.EmailFailed).SubjectId);
    }
}
