using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-13.5")]
public class CandidateTransitionTests
{
    public static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The whole state machine as the entity's methods can fire it: every other pair must be refused. <c>Invite</c> and
    /// <c>AwaitReview</c> have no method of their own; <c>Invited</c> submits to <c>DetailsSubmitted</c> (no review here).
    /// </summary>
    private static readonly Dictionary<(CandidateStatus From, CandidateTrigger Trigger), CandidateStatus> Legal = new()
    {
        [(CandidateStatus.Invited, CandidateTrigger.Submit)] = CandidateStatus.DetailsSubmitted,
        [(CandidateStatus.Invited, CandidateTrigger.RegenerateLink)] = CandidateStatus.Invited,
        [(CandidateStatus.Invited, CandidateTrigger.ResendLink)] = CandidateStatus.Invited,
        [(CandidateStatus.Invited, CandidateTrigger.CorrectInvitation)] = CandidateStatus.Invited,
        [(CandidateStatus.Invited, CandidateTrigger.Close)] = CandidateStatus.Closed,
        [(CandidateStatus.ContractReady, CandidateTrigger.Close)] = CandidateStatus.Closed,
        [(CandidateStatus.DetailsSubmitted, CandidateTrigger.GenerateAgreement)] = CandidateStatus.ContractReady,
        [(CandidateStatus.PendingReview, CandidateTrigger.GenerateAgreement)] = CandidateStatus.ContractReady,
        [(CandidateStatus.PendingReview, CandidateTrigger.RequestChanges)] = CandidateStatus.Invited,
        [(CandidateStatus.PendingReview, CandidateTrigger.Close)] = CandidateStatus.Closed,
        [(CandidateStatus.ContractReady, CandidateTrigger.RegenerateLink)] = CandidateStatus.ContractReady,
        [(CandidateStatus.ContractReady, CandidateTrigger.ResendLink)] = CandidateStatus.ContractReady,
        [(CandidateStatus.ContractReady, CandidateTrigger.SignAgreement)] = CandidateStatus.ContractSigned,
        [(CandidateStatus.ContractSigned, CandidateTrigger.CloseSigned)] = CandidateStatus.Closed,
        [(CandidateStatus.ReadyForActivation, CandidateTrigger.CloseSigned)] = CandidateStatus.Closed,
        [(CandidateStatus.ContractSigned, CandidateTrigger.RegenerateLink)] = CandidateStatus.ContractSigned,
        [(CandidateStatus.ContractSigned, CandidateTrigger.ResendLink)] = CandidateStatus.ContractSigned,
        [(CandidateStatus.ContractSigned, CandidateTrigger.CompleteInduction)] = CandidateStatus.ReadyForActivation,
        [(CandidateStatus.ReadyForActivation, CandidateTrigger.Activate)] = CandidateStatus.Active,
    };

    private static readonly CandidateTrigger[] FireableTriggers =
    [
        CandidateTrigger.Submit, CandidateTrigger.GenerateAgreement, CandidateTrigger.RequestChanges, CandidateTrigger.Close,
        CandidateTrigger.RegenerateLink, CandidateTrigger.ResendLink, CandidateTrigger.CorrectInvitation, CandidateTrigger.Activate, CandidateTrigger.SignAgreement, CandidateTrigger.CompleteInduction,
        CandidateTrigger.CloseSigned,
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
            // An activated candidate refuses a second activation as "already converted", not as a transition: CandidateActivationTests.
            foreach (var trigger in FireableTriggers.Where(trigger =>
                !Legal.ContainsKey((status, trigger)) && (status, trigger) != (CandidateStatus.Active, CandidateTrigger.Activate)))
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
            case CandidateTrigger.Close:
                candidate.Close("Not suitable.");
                break;
            case CandidateTrigger.CloseSigned:
                candidate.CloseSigned(new SignedClosing(ClosingOutcome.EnteredInError, Note: "Twice."), null, false, WorkCalendar.Today(Now));
                break;
            case CandidateTrigger.RegenerateLink:
                candidate.RegenerateToken(Now);
                break;
            case CandidateTrigger.CorrectInvitation:
                candidate.CorrectInvitation(
                    new InvitationCorrection("New Name", candidate.Email, candidate.PositionTitle, null, null), WorkCalendar.Today(Now));
                break;
            case CandidateTrigger.ResendLink:
                // Far enough ahead that the link has expired in every status the walk above can reach.
                candidate.ResendExpiredLink(DateTimeOffset.UtcNow.AddDays(30));
                break;
            case CandidateTrigger.Activate:
                candidate.Activate(WorkCalendar.Today(Now));
                break;
            case CandidateTrigger.SignAgreement:
                candidate.SignAgreement();
                break;
            case CandidateTrigger.CompleteInduction:
                candidate.CompleteInduction();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(trigger));
        }
    }

    [Fact]
    public void The_table_covers_every_status_and_trigger()
    {
        // 9 x 11 = 99 pairs: 19 legal, 79 refused here, and Active + Activate (refused as already converted) in CandidateActivationTests.
        Assert.Equal(19, LegalTransitions().Count);
        Assert.Equal(79, IllegalTransitions().Count);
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

    [Trait("AC", "AC-46.7")]
    [Trait("AC", "AC-46.1")]
    [Trait("AC", "AC-46.15")]
    [Trait("AC", "AC-13.23")]
    [Trait("AC", "AC-17.3")]
    [Trait("AC", "AC-17.8")]
    [Trait("AC", "AC-17.12")]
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
    [Trait("AC", "AC-17.8")]
    [Trait("AC", "AC-17.12")]
    [Theory]
    [MemberData(nameof(IllegalTransitions))]
    public void An_illegal_transition_throws_and_changes_nothing(CandidateStatus from, CandidateTrigger trigger)
    {
        var candidate = InStatus(from);
        var tokenHash = candidate.TokenHash;
        var reviewNote = candidate.ReviewNote;
        var submittedAt = candidate.SubmittedAt;

        var exception = Assert.Throws<DomainException>(() => Fire(candidate, trigger));

        // Closing an activated or closed candidate is told to HR in a sentence; every other refusal names the trigger and status.
        if (trigger is CandidateTrigger.Close or CandidateTrigger.CloseSigned && from is CandidateStatus.Active or CandidateStatus.Closed)
        {
            Assert.Equal(
                from == CandidateStatus.Active
                    ? "This candidate was already activated and can no longer be closed."
                    : "This candidate is already closed.",
                exception.Message);
        }
        else
        {
            Assert.Contains(trigger.ToString(), exception.Message);
            Assert.Contains(from.ToString(), exception.Message);
        }

        Assert.Equal(from, candidate.Status);
        Assert.Equal(tokenHash, candidate.TokenHash);
        Assert.Equal(reviewNote, candidate.ReviewNote);
        Assert.Equal(submittedAt, candidate.SubmittedAt);
    }

    [Fact]
    public void Closed_is_final()
    {
        foreach (var trigger in FireableTriggers)
        {
            Assert.Throws<DomainException>(() => Fire(InStatus(CandidateStatus.Closed), trigger));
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
        Assert.Equal(LinkToken.Hash(token), candidate.TokenHash);
        Assert.Equal(Now.AddHours(2) + Candidate.TokenLifetime, candidate.TokenExpiresAt);
    }
}
