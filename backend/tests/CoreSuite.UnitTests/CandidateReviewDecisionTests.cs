using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-13.5")]
public class CandidateReviewDecisionTests
{
    [Theory]
    [InlineData(CandidateTrigger.RequestChanges)]
    [InlineData(CandidateTrigger.Reject)]
    public void A_review_decision_stores_its_trimmed_reason(CandidateTrigger trigger)
    {
        var candidate = CandidateTransitionTests.InStatus(CandidateStatus.PendingReview);
        var reason = new string('r', Candidate.ReviewNoteMaxLength);

        if (trigger == CandidateTrigger.Reject)
        {
            candidate.Reject($"  {reason}  ");
        }
        else
        {
            candidate.RequestChanges($"  {reason}  ", DateTimeOffset.UtcNow);
        }

        Assert.Equal(reason, candidate.ReviewNote);
    }

    [Theory]
    [InlineData(CandidateTrigger.RequestChanges, null)]
    [InlineData(CandidateTrigger.RequestChanges, "")]
    [InlineData(CandidateTrigger.RequestChanges, "   ")]
    [InlineData(CandidateTrigger.Reject, null)]
    [InlineData(CandidateTrigger.Reject, "")]
    [InlineData(CandidateTrigger.Reject, "   ")]
    public void A_review_decision_without_a_reason_is_refused(CandidateTrigger trigger, string? reason)
    {
        var candidate = CandidateTransitionTests.InStatus(CandidateStatus.PendingReview);

        var exception = Assert.Throws<DomainException>(() => Decide(candidate, trigger, reason!));

        Assert.Equal("Reason is required.", exception.Message);
        Assert.Equal(CandidateStatus.PendingReview, candidate.Status);
        Assert.Null(candidate.ReviewNote);
    }

    [Theory]
    [InlineData(CandidateTrigger.RequestChanges)]
    [InlineData(CandidateTrigger.Reject)]
    public void A_reason_longer_than_1000_characters_is_refused(CandidateTrigger trigger)
    {
        var candidate = CandidateTransitionTests.InStatus(CandidateStatus.PendingReview);

        var exception = Assert.Throws<DomainException>(
            () => Decide(candidate, trigger, new string('r', Candidate.ReviewNoteMaxLength + 1)));

        Assert.Equal("Reason must be at most 1000 characters.", exception.Message);
        Assert.Equal(CandidateStatus.PendingReview, candidate.Status);
    }

    private static void Decide(Candidate candidate, CandidateTrigger trigger, string reason)
    {
        if (trigger == CandidateTrigger.Reject)
        {
            candidate.Reject(reason);
        }
        else
        {
            candidate.RequestChanges(reason, DateTimeOffset.UtcNow);
        }
    }
}
