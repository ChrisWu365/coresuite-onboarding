using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Dashboard.AttentionCounts;
using CoreSuite.Modules.Hr.Outbox;
using static CoreSuite.IntegrationTests.DashboardKit;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DashboardAttentionCountsTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-23.10")]
    public async Task The_counts_follow_candidates_in_review_and_failed_emails_only()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var before = await AttentionCountsAsync(admin);

        await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        await factory.NewCandidateInAsync(admin, CandidateStatus.ContractReady);
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Sent, DateTimeOffset.UtcNow);
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Cancelled, DateTimeOffset.UtcNow);
        var after = await AttentionCountsAsync(admin);

        Assert.Equal(before.CandidatesNeedingYou + 1, after.CandidatesNeedingYou);
        Assert.Equal(before.FailedEmails + 1, after.FailedEmails);
    }

    [Fact]
    [Trait("AC", "AC-23.10")]
    [Trait("AC", "AC-23.13")]
    public async Task With_nothing_to_do_both_counts_are_zero()
    {
        var counts = await factory.InEmptyDatabaseAsync(db => new AttentionCountsHandler(db, FakeMember.All).HandleAsync(CancellationToken.None));

        Assert.Equal((0, 0), (counts.CandidatesNeedingYou, counts.FailedEmails));
    }
}
