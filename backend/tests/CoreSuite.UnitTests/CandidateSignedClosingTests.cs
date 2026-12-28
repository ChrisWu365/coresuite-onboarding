using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using CsCheck;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

/// <summary>The entity rules of closing a candidate who has signed the agreement (slice 49).</summary>
public class CandidateSignedClosingTests
{
    private static readonly DateOnly Today = new(2027, 1, 6);
    private static readonly DateOnly SignedOn = new(2027, 1, 2);

    private static SignedClosing Withdrew(DateOnly? on, string? note = null) =>
        new(ClosingOutcome.Withdrew, on, WithdrawalNotice.Phone, Note: note);

    private static void AssertRefused(Candidate candidate, SignedClosing closing, string field, DateOnly? signedOn, bool inductionSigned = false)
    {
        var status = candidate.Status;
        var error = Assert.Throws<DomainException>(() => candidate.CloseSigned(closing, signedOn, inductionSigned, Today)).Error;
        Assert.Equal((ErrorKind.Validation, field), (error.Kind, error.Field));
        Assert.Equal((status, null, null), (candidate.Status, candidate.ClosingOutcome, candidate.ReviewNote));
    }

    [Theory]
    [InlineData(CandidateStatus.ContractSigned)]
    [InlineData(CandidateStatus.ReadyForActivation)]
    [Trait("AC", "AC-46.8")]
    public void A_withdrawal_closes_a_signed_candidate_and_records_day_way_and_note(CandidateStatus status)
    {
        var candidate = InStatus(status);

        candidate.CloseSigned(Withdrew(SignedOn, "  Moved away.  "), SignedOn, false, Today);

        Assert.Equal(CandidateStatus.Closed, candidate.Status);
        Assert.Equal(
            (ClosingOutcome.Withdrew, SignedOn, WithdrawalNotice.Phone, null, "Moved away."),
            (candidate.ClosingOutcome, candidate.WithdrewOn, candidate.WithdrewBy, candidate.UnmetCondition, candidate.ReviewNote));
    }

    [Fact]
    [Trait("AC", "AC-46.9")]
    public void An_unmet_condition_is_stored_without_withdrawal_fields()
    {
        var candidate = InStatus(CandidateStatus.ContractSigned);

        candidate.CloseSigned(new(ClosingOutcome.ConditionNotMet, Condition: OfferCondition.HsInduction, Note: " "), SignedOn, false, Today);

        Assert.Equal(
            (ClosingOutcome.ConditionNotMet, null, null, OfferCondition.HsInduction, null),
            (candidate.ClosingOutcome, candidate.WithdrewOn, candidate.WithdrewBy, candidate.UnmetCondition, candidate.ReviewNote));
    }

    [Theory]
    [InlineData("toldOn")]
    [InlineData("toldBy")]
    [Trait("AC", "AC-46.8")]
    public void A_withdrawal_needs_the_day_and_the_way(string missing)
    {
        var closing = missing == "toldOn" ? Withdrew(null) : new SignedClosing(ClosingOutcome.Withdrew, SignedOn);

        AssertRefused(InStatus(CandidateStatus.ContractSigned), closing, missing, SignedOn);
    }

    [Theory]
    [InlineData(ClosingOutcome.ConditionNotMet, null, null, "condition")]
    [InlineData(ClosingOutcome.ConditionNotMet, OfferCondition.Other, null, "note")]
    [InlineData(ClosingOutcome.ConditionNotMet, OfferCondition.Other, "   ", "note")]
    [InlineData(ClosingOutcome.EnteredInError, null, null, "note")]
    [InlineData(ClosingOutcome.EnteredInError, OfferCondition.RightToWork, "Twice.", "condition")]
    [Trait("AC", "AC-46.9")]
    [Trait("AC", "AC-46.10")]
    public void Each_outcome_requires_its_own_fields(ClosingOutcome outcome, OfferCondition? condition, string? note, string field) =>
        AssertRefused(InStatus(CandidateStatus.ContractSigned), new(outcome, Condition: condition, Note: note), field, SignedOn);

    [Theory]
    [InlineData(ClosingOutcome.ConditionNotMet, "toldOn")]
    [InlineData(ClosingOutcome.EnteredInError, "toldBy")]
    [InlineData(ClosingOutcome.Withdrew, "condition")]
    [Trait("AC", "AC-49.2")]
    public void A_field_of_another_outcome_is_refused_under_its_name(ClosingOutcome outcome, string field)
    {
        var closing = new SignedClosing(
            outcome,
            field == "toldOn" || outcome == ClosingOutcome.Withdrew ? SignedOn : null,
            field == "toldBy" || outcome == ClosingOutcome.Withdrew ? WithdrawalNotice.Email : null,
            field == "condition" || outcome == ClosingOutcome.ConditionNotMet ? OfferCondition.RightToWork : null,
            "A note.");

        AssertRefused(InStatus(CandidateStatus.ContractSigned), closing, field, SignedOn);
    }

    [Fact]
    [Trait("AC", "AC-49.2")]
    public void The_note_has_at_most_500_characters_after_trimming()
    {
        var candidate = InStatus(CandidateStatus.ContractSigned);
        AssertRefused(candidate, new(ClosingOutcome.EnteredInError, Note: new string('x', 501)), "note", SignedOn);

        candidate.CloseSigned(new(ClosingOutcome.EnteredInError, Note: $" {new string('x', 500)} "), SignedOn, false, Today);

        Assert.Equal(500, candidate.ReviewNote!.Length);
    }

    [Fact]
    [Trait("AC", "AC-46.8")]
    [Trait("AC", "AC-49.10")]
    public void The_told_day_is_accepted_exactly_from_the_signing_day_to_today()
    {
        var days = Gen.Int[-800, 800];
        Gen.Select(days, Gen.Int[0, 800], Gen.Bool).Sample(
            (told, sinceSigned, hasSignature) =>
            {
                var toldOn = Today.AddDays(told);
                DateOnly? signedOn = hasSignature ? Today.AddDays(-sinceSigned) : null;
                var candidate = InStatus(CandidateStatus.ContractSigned);
                var allowed = toldOn <= Today && (signedOn is null || toldOn >= signedOn);

                var error = Record.Exception(() => candidate.CloseSigned(Withdrew(toldOn), signedOn, false, Today)) as DomainException;

                return allowed
                    ? error is null && candidate.Status == CandidateStatus.Closed
                    : error?.Error.Field == "toldOn" && candidate.Status == CandidateStatus.ContractSigned;
            },
            iter: 2000);
    }

    [Fact]
    [Trait("AC", "AC-46.9")]
    public void The_induction_cannot_be_the_unmet_condition_once_it_is_signed() => AssertRefused(
        InStatus(CandidateStatus.ReadyForActivation),
        new(ClosingOutcome.ConditionNotMet, Condition: OfferCondition.HsInduction), "condition", SignedOn, inductionSigned: true);

    [Fact]
    [Trait("AC", "AC-49.10")]
    public void A_ready_candidate_without_an_induction_may_be_closed_for_the_induction()
    {
        var candidate = InStatus(CandidateStatus.ReadyForActivation);

        candidate.CloseSigned(new(ClosingOutcome.ConditionNotMet, Condition: OfferCondition.HsInduction), null, false, Today);

        Assert.Equal(CandidateStatus.Closed, candidate.Status);
    }

    [Theory]
    [InlineData(CandidateStatus.Active)]
    [InlineData(CandidateStatus.Closed)]
    [Trait("AC", "AC-46.14")]
    public void An_active_or_closed_candidate_is_a_conflict_before_any_field_is_judged(CandidateStatus status)
    {
        var candidate = InStatus(status);

        var error = Assert.Throws<DomainException>(() => candidate.CloseSigned(Withdrew(null), null, false, Today)).Error;

        Assert.Equal(ErrorKind.Conflict, error.Kind);
        Assert.Equal(status, candidate.Status);
    }
}
