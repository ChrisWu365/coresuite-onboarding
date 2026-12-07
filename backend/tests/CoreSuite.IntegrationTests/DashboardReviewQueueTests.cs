using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Dashboard.ReviewQueue;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.DashboardKit;

namespace CoreSuite.IntegrationTests;

[Collection(SharedApiDefinition.Name)]
public class DashboardReviewQueueTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-06.13")]
    public async Task The_queue_lists_pending_review_candidates_oldest_submission_first()
    {
        using var admin = await AdminAsync();
        // Created in the opposite order to the submissions, so ordering by id would give a different result.
        var created = new[]
        {
            (await CreateAsync(admin)).Candidate.Id,
            (await CreateAsync(admin)).Candidate.Id,
            (await CreateAsync(admin)).Candidate.Id,
        };
        await factory.MoveToAsync(created[1], CandidateStatus.PendingReview);
        await factory.MoveToAsync(created[2], CandidateStatus.PendingReview);
        await factory.MoveToAsync(created[0], CandidateStatus.PendingReview);
        var (first, second, third) = (created[1], created[2], created[0]);

        var queue = await ReviewQueueAsync(admin);

        Assert.Equal(queue.Items.Count, queue.Count);
        var mine = queue.Items.Where(item => created.Contains(item.Id)).ToList();
        Assert.Equal([first, second, third], mine.Select(item => item.Id));
        Assert.Equal([CandidateStatus.PendingReview, CandidateStatus.PendingReview, CandidateStatus.PendingReview], mine.Select(item => item.Status));
        Assert.All(mine, item => Assert.False(string.IsNullOrWhiteSpace(item.FullName)));
    }

    [Fact]
    [Trait("AC", "AC-06.13")]
    [Trait("AC", "AC-13.20")]
    public async Task Candidates_in_other_statuses_are_not_queued()
    {
        using var admin = await AdminAsync();
        var others = new List<Guid>();
        foreach (var status in new[] { CandidateStatus.Invited, CandidateStatus.DetailsSubmitted, CandidateStatus.ContractReady, CandidateStatus.ReadyForActivation, CandidateStatus.Rejected })
        {
            others.Add((await factory.NewCandidateInAsync(admin, status)).Id);
        }

        var queue = await ReviewQueueAsync(admin);

        Assert.DoesNotContain(queue.Items, item => others.Contains(item.Id));
        Assert.All(queue.Items, item => Assert.True(item.Status == CandidateStatus.PendingReview));
    }

    [Fact]
    [Trait("AC", "AC-06.13")]
    public async Task With_nobody_waiting_the_queue_is_empty_with_a_zero_count()
    {
        var queue = await factory.InEmptyDatabaseAsync(db => new ReviewQueueHandler(db).HandleAsync(CancellationToken.None));

        Assert.Equal(0, queue.Count);
        Assert.Empty(queue.Items);
    }
}
