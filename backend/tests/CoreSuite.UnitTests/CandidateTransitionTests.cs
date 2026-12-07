using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class CandidateTransitionTests
{
    public static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The whole state machine: every pair that is not listed here must be refused.</summary>
    private static readonly Dictionary<(CandidateStatus From, CandidateTrigger Trigger), CandidateStatus> Legal = new()
    {
        [(CandidateStatus.Draft, CandidateTrigger.Submit)] = CandidateStatus.Submitted,
        [(CandidateStatus.Draft, CandidateTrigger.RegenerateLink)] = CandidateStatus.Draft,
        [(CandidateStatus.Draft, CandidateTrigger.ResendLink)] = CandidateStatus.Draft,
        [(CandidateStatus.Submitted, CandidateTrigger.StartReview)] = CandidateStatus.PendingReview,
        [(CandidateStatus.PendingReview, CandidateTrigger.Approve)] = CandidateStatus.Approved,
        [(CandidateStatus.PendingReview, CandidateTrigger.Reject)] = CandidateStatus.Rejected,
        [(CandidateStatus.PendingReview, CandidateTrigger.RequestChanges)] = CandidateStatus.ChangesRequested,
        [(CandidateStatus.ChangesRequested, CandidateTrigger.Submit)] = CandidateStatus.Submitted,
        [(CandidateStatus.ChangesRequested, CandidateTrigger.RegenerateLink)] = CandidateStatus.ChangesRequested,
        [(CandidateStatus.ChangesRequested, CandidateTrigger.ResendLink)] = CandidateStatus.ChangesRequested,
    };

    public static TheoryData<CandidateStatus, CandidateTrigger, CandidateStatus> LegalTransitions()
    {
        var data = new TheoryData<CandidateStatus, CandidateTrigger, CandidateStatus>();
        foreach (var (key, to) in Legal)
        {
            data.Add(key.From, key.Trigger, to);
        }

        return data;
    }

    public static TheoryData<CandidateStatus, CandidateTrigger> IllegalTransitions()
    {
        var data = new TheoryData<CandidateStatus, CandidateTrigger>();
        foreach (var status in Enum.GetValues<CandidateStatus>())
        {
            foreach (var trigger in Enum.GetValues<CandidateTrigger>().Where(trigger => !Legal.ContainsKey((status, trigger))))
            {
                data.Add(status, trigger);
            }
        }

        return data;
    }

    public static Candidate NewCandidate() => Candidate.Create("Jane Doe", "jane@example.com", "Site Manager", Now).Candidate;

    /// <summary>Walks a new candidate to the given status through the public methods only.</summary>
    public static Candidate InStatus(CandidateStatus status)
    {
        var candidate = NewCandidate();
        if (status == CandidateStatus.Draft)
        {
            return candidate;
        }

        candidate.FillAndSubmit(Now);
        if (status == CandidateStatus.Submitted)
        {
            return candidate;
        }

        candidate.StartReview();
        switch (status)
        {
            case CandidateStatus.Approved:
                candidate.Approve();
                break;
            case CandidateStatus.Rejected:
                candidate.Reject("Not suitable.");
                break;
            case CandidateStatus.ChangesRequested:
                candidate.RequestChanges("Phone number is wrong.", DateTimeOffset.UtcNow);
                break;
        }

        Assert.Equal(status, candidate.Status);
        return candidate;
    }

    private static void Fire(Candidate candidate, CandidateTrigger trigger)
    {
        switch (trigger)
        {
            case CandidateTrigger.Submit:
                candidate.FillAndSubmit(Now);
                break;
            case CandidateTrigger.StartReview:
                candidate.StartReview();
                break;
            case CandidateTrigger.RequestChanges:
                candidate.RequestChanges("Please fix the address.", DateTimeOffset.UtcNow);
                break;
            case CandidateTrigger.Approve:
                candidate.Approve();
                break;
            case CandidateTrigger.Reject:
                candidate.Reject("Not suitable.");
                break;
            case CandidateTrigger.RegenerateLink:
                candidate.RegenerateToken(Now);
                break;
            case CandidateTrigger.ResendLink:
                // Far enough ahead that the link has expired in every status the walk above can reach.
                candidate.ResendExpiredLink(DateTimeOffset.UtcNow.AddDays(30));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(trigger));
        }
    }

    [Fact]
    public void The_table_covers_every_status_and_trigger()
    {
        // 6 statuses x 7 triggers; 10 legal moves leave 32 that must be refused.
        Assert.Equal(10, LegalTransitions().Count);
        Assert.Equal(32, IllegalTransitions().Count);
    }

    [Theory]
    [MemberData(nameof(LegalTransitions))]
    public void A_legal_transition_moves_to_the_expected_status(CandidateStatus from, CandidateTrigger trigger, CandidateStatus to)
    {
        var candidate = InStatus(from);

        Fire(candidate, trigger);

        Assert.Equal(to, candidate.Status);
    }

    [Theory]
    [MemberData(nameof(IllegalTransitions))]
    public void An_illegal_transition_throws_and_changes_nothing(CandidateStatus from, CandidateTrigger trigger)
    {
        var candidate = InStatus(from);
        var tokenHash = candidate.TokenHash;
        var reviewNote = candidate.ReviewNote;
        var submittedAt = candidate.SubmittedAt;

        var exception = Assert.Throws<DomainException>(() => Fire(candidate, trigger));

        Assert.Contains(trigger.ToString(), exception.Message);
        Assert.Contains(from.ToString(), exception.Message);
        Assert.Equal(from, candidate.Status);
        Assert.Equal(tokenHash, candidate.TokenHash);
        Assert.Equal(reviewNote, candidate.ReviewNote);
        Assert.Equal(submittedAt, candidate.SubmittedAt);
    }

    [Theory]
    [InlineData(CandidateStatus.Approved)]
    [InlineData(CandidateStatus.Rejected)]
    public void Final_statuses_refuse_every_trigger(CandidateStatus final)
    {
        foreach (var trigger in Enum.GetValues<CandidateTrigger>())
        {
            Assert.Throws<DomainException>(() => Fire(InStatus(final), trigger));
        }
    }

    [Fact]
    public void A_candidate_can_go_around_the_changes_loop_and_be_approved()
    {
        var candidate = InStatus(CandidateStatus.ChangesRequested);

        candidate.FillAndSubmit(Now.AddHours(1), CandidateFill.ValidIdentity with { Phone = "021 555 0111" });
        candidate.StartReview();
        candidate.Approve();

        Assert.Equal(CandidateStatus.Approved, candidate.Status);
        Assert.Equal("021 555 0111", candidate.Phone);
        Assert.Equal(Now.AddHours(1), candidate.SubmittedAt);
    }

    [Theory]
    [InlineData(CandidateTrigger.RequestChanges)]
    [InlineData(CandidateTrigger.Reject)]
    public void A_review_decision_stores_its_trimmed_reason(CandidateTrigger trigger)
    {
        var candidate = InStatus(CandidateStatus.PendingReview);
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
        var candidate = InStatus(CandidateStatus.PendingReview);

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
        var candidate = InStatus(CandidateStatus.PendingReview);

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
