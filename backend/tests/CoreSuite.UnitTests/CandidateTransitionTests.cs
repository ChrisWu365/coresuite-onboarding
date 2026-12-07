using System.Reflection;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-13.5")]
public class CandidateTransitionTests
{
    public static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The whole state machine as the entity's methods can fire it: every pair that is not listed here must be refused.
    /// <c>Invite</c> (inside <c>Create</c>) and <c>AwaitReview</c> (inside <c>Submit</c>) have no method of their own.
    /// Submitting from <c>Invited</c> reaches <c>DetailsSubmitted</c> here because the test candidate has no review.
    /// </summary>
    private static readonly Dictionary<(CandidateStatus From, CandidateTrigger Trigger), CandidateStatus> Legal = new()
    {
        [(CandidateStatus.Invited, CandidateTrigger.Submit)] = CandidateStatus.DetailsSubmitted,
        [(CandidateStatus.Invited, CandidateTrigger.RegenerateLink)] = CandidateStatus.Invited,
        [(CandidateStatus.Invited, CandidateTrigger.ResendLink)] = CandidateStatus.Invited,
        [(CandidateStatus.DetailsSubmitted, CandidateTrigger.GenerateAgreement)] = CandidateStatus.ContractReady,
        [(CandidateStatus.PendingReview, CandidateTrigger.GenerateAgreement)] = CandidateStatus.ContractReady,
        [(CandidateStatus.PendingReview, CandidateTrigger.RequestChanges)] = CandidateStatus.Invited,
        [(CandidateStatus.PendingReview, CandidateTrigger.Reject)] = CandidateStatus.Rejected,
        [(CandidateStatus.ContractReady, CandidateTrigger.RegenerateLink)] = CandidateStatus.ContractReady,
        [(CandidateStatus.ContractReady, CandidateTrigger.ResendLink)] = CandidateStatus.ContractReady,
        [(CandidateStatus.ContractReady, CandidateTrigger.Convert)] = CandidateStatus.Active,
        [(CandidateStatus.ContractReady, CandidateTrigger.SignAgreement)] = CandidateStatus.ContractSigned,
        [(CandidateStatus.ContractSigned, CandidateTrigger.Convert)] = CandidateStatus.Active,
        [(CandidateStatus.ReadyForActivation, CandidateTrigger.Convert)] = CandidateStatus.Active,
    };

    private static readonly CandidateTrigger[] FireableTriggers =
    [
        CandidateTrigger.Submit, CandidateTrigger.GenerateAgreement, CandidateTrigger.RequestChanges, CandidateTrigger.Reject,
        CandidateTrigger.RegenerateLink, CandidateTrigger.ResendLink, CandidateTrigger.Convert, CandidateTrigger.SignAgreement,
    ];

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
            foreach (var trigger in FireableTriggers.Where(trigger => !Legal.ContainsKey((status, trigger))))
            {
                data.Add(status, trigger);
            }
        }

        return data;
    }

    /// <summary>An invited candidate whose agreement terms are all set; <paramref name="review"/> sends its details to HR before the agreement.</summary>
    public static Candidate NewCandidate(bool review = false) => Candidate.Create(
        "Jane Doe", "jane@example.com", "Site Manager", Now, payRate: 25.5m, startDate: new DateOnly(2026, 12, 20),
        requireReviewBeforeContract: review, contractTemplateVersionId: Guid.NewGuid()).Candidate;

    /// <summary>
    /// Walks a new candidate to the given status through the public methods. <c>Draft</c> (never stored),
    /// <c>ReadyForActivation</c> and <c>Active</c> have no way in yet (slices 16 and 17); those are set the way the data
    /// migration leaves such rows, through the private setter.
    /// </summary>
    public static Candidate InStatus(CandidateStatus status)
    {
        var candidate = NewCandidate(review: status is CandidateStatus.PendingReview or CandidateStatus.Rejected);
        switch (status)
        {
            case CandidateStatus.Invited:
                break;
            case CandidateStatus.DetailsSubmitted:
                candidate.FillAndSubmit(Now);
                break;
            case CandidateStatus.PendingReview:
                candidate.FillAndSubmit(Now);
                break;
            case CandidateStatus.ContractReady:
                candidate.FillAndSubmit(Now);
                candidate.AgreementGeneratedOnSubmit();
                break;
            case CandidateStatus.ContractSigned:
                candidate.FillAndSubmit(Now);
                candidate.AgreementGeneratedOnSubmit();
                candidate.SignAgreement();
                break;
            case CandidateStatus.Rejected:
                candidate.FillAndSubmit(Now);
                candidate.Reject("Not suitable.");
                break;
            default:
                candidate.Fill(Now);
                typeof(Candidate).GetProperty(nameof(Candidate.Status), BindingFlags.Public | BindingFlags.Instance)!.SetValue(candidate, status);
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
            case CandidateTrigger.GenerateAgreement:
                if (candidate.Status == CandidateStatus.DetailsSubmitted)
                {
                    candidate.AgreementGeneratedOnSubmit();
                }
                else
                {
                    candidate.AgreementGeneratedAfterReview(Now);
                }

                break;
            case CandidateTrigger.RequestChanges:
                candidate.RequestChanges("Please fix the address.", DateTimeOffset.UtcNow);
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
            case CandidateTrigger.Convert:
                candidate.ConvertToEmployee();
                break;
            case CandidateTrigger.SignAgreement:
                candidate.SignAgreement();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(trigger));
        }
    }

    [Fact]
    public void The_table_covers_every_status_and_trigger()
    {
        // 9 statuses x 8 fireable triggers; 13 legal moves leave 59 that must be refused.
        Assert.Equal(13, LegalTransitions().Count);
        Assert.Equal(59, IllegalTransitions().Count);
    }

    [Fact]
    public void A_new_candidate_is_invited_with_its_terms_and_a_seven_day_link()
    {
        var candidate = NewCandidate(review: true);

        Assert.Equal(CandidateStatus.Invited, candidate.Status);
        Assert.Equal(new DateOnly(2026, 12, 20), candidate.StartDate);
        Assert.True(candidate.RequireReviewBeforeContract);
        Assert.NotNull(candidate.ContractTemplateVersionId);
        Assert.Equal(Now.AddDays(7), candidate.TokenExpiresAt);
    }

    [Trait("AC", "AC-13.23")]
    [Theory]
    [MemberData(nameof(LegalTransitions))]
    public void A_legal_transition_moves_to_the_expected_status(CandidateStatus from, CandidateTrigger trigger, CandidateStatus to)
    {
        var candidate = InStatus(from);

        Fire(candidate, trigger);

        Assert.Equal(to, candidate.Status);
    }

    [Trait("AC", "AC-13.23")]
    [Trait("AC", "AC-13.7")]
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

    [Fact]
    public void Rejected_is_final()
    {
        foreach (var trigger in FireableTriggers)
        {
            Assert.Throws<DomainException>(() => Fire(InStatus(CandidateStatus.Rejected), trigger));
        }
    }

    [Fact]
    public void Submitting_without_a_review_stops_at_details_submitted_and_with_a_review_at_pending_review()
    {
        Assert.Equal(CandidateStatus.DetailsSubmitted, InStatus(CandidateStatus.DetailsSubmitted).Status);
        var reviewed = NewCandidate(review: true);

        reviewed.FillAndSubmit(Now);

        Assert.Equal(CandidateStatus.PendingReview, reviewed.Status);
        Assert.Equal(Now, reviewed.SubmittedAt);
    }

    [Fact]
    public void A_candidate_can_go_around_the_changes_loop_and_have_the_agreement_generated()
    {
        var candidate = InStatus(CandidateStatus.PendingReview);
        candidate.RequestChanges("Phone number is wrong.", DateTimeOffset.UtcNow);
        Assert.Equal(CandidateStatus.Invited, candidate.Status);
        Assert.Equal("Phone number is wrong.", candidate.ReviewNote);

        candidate.FillAndSubmit(Now.AddHours(1), CandidateFill.ValidIdentity with { Phone = "021 555 0111" });
        var token = candidate.AgreementGeneratedAfterReview(Now.AddHours(2));

        Assert.Equal(CandidateStatus.ContractReady, candidate.Status);
        Assert.Equal("021 555 0111", candidate.Phone);
        Assert.Equal(Now.AddHours(1), candidate.SubmittedAt);
        Assert.Null(candidate.ReviewNote);
        // Approval replaces the link the candidate held.
        Assert.Equal(CandidateToken.Hash(token), candidate.TokenHash);
        Assert.Equal(Now.AddHours(2) + Candidate.TokenLifetime, candidate.TokenExpiresAt);
    }
}
