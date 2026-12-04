using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.CandidateTransitionTests;

namespace CoreSuite.UnitTests;

public class CandidateLinkExpiryTests
{
    [Fact]
    [Trait("AC", "AC-02.35")]
    public void Requesting_changes_restarts_the_link_expiry_from_that_moment()
    {
        var (candidate, _) = Candidate.Create("Jane Doe", "jane@example.com", "Cook", Now);
        candidate.Submit(ValidSubmission, Now);
        candidate.StartReview();
        // Review took longer than the link lifetime: the old expiry is already past.
        var reviewedAt = Now + Candidate.TokenLifetime + TimeSpan.FromDays(3);
        Assert.True(candidate.IsTokenExpired(reviewedAt));

        candidate.RequestChanges("Phone number is wrong.", reviewedAt);

        Assert.Equal(reviewedAt + Candidate.TokenLifetime, candidate.TokenExpiresAt);
        Assert.Equal(TimeSpan.FromDays(7), Candidate.TokenLifetime);
        Assert.False(candidate.IsTokenExpired(reviewedAt));
    }

    [Fact]
    [Trait("AC", "AC-02.35")]
    public void A_refused_request_for_changes_leaves_the_expiry_alone()
    {
        var (candidate, _) = Candidate.Create("Jane Doe", "jane@example.com", "Cook", Now);
        var before = candidate.TokenExpiresAt;

        Assert.Throws<DomainException>(() => candidate.RequestChanges("Too early.", Now.AddDays(5)));

        Assert.Equal(before, candidate.TokenExpiresAt);
    }
}
