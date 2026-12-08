using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using CoreSuite.TestSupport;
using static CoreSuite.UnitTests.CandidateTransitionTests;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

/// <summary>The pure rules of the H&amp;S induction (Slice 16): completion, scoring, access and the signature.</summary>
public class InductionRulesTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 8, 1, 0, 0, TimeSpan.Zero);

    private static HsQuiz Quiz() => HsQuiz.Create(
    [
        new HsQuizQuestion("One?", ["a", "b", "c"], 1),
        new HsQuizQuestion("Two?", ["a", "b"], 0),
        new HsQuizQuestion("Three?", ["a", "b", "c", "d"], 3),
    ]).Value;

    private static CandidateHsVersion NewRow() => new(Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    [Trait("AC", "AC-16.3")]
    public void A_failed_attempt_counts_and_completes_nothing_and_a_pass_completes_with_its_time()
    {
        var row = NewRow();

        row.RecordQuizAttempt(false, At);
        row.RecordQuizAttempt(false, At);
        Assert.Equal((2, false, null), (row.QuizAttempts, row.IsCompleted, row.Completion));

        row.RecordQuizAttempt(true, At);
        Assert.Equal((3, true, HsCompletion.QuizPassed, At), (row.QuizAttempts, row.IsCompleted, row.Completion, row.CompletedAt));
    }

    [Fact]
    [Trait("AC", "AC-16.5")]
    public void A_completed_version_is_final_a_later_answer_or_read_changes_nothing()
    {
        var row = NewRow();
        row.RecordQuizAttempt(true, At);

        row.RecordQuizAttempt(false, At.AddHours(1));
        row.RecordQuizAttempt(true, At.AddHours(2));
        row.ConfirmRead(At.AddHours(3));

        Assert.Equal((1, At, HsCompletion.QuizPassed), (row.QuizAttempts, row.CompletedAt, row.Completion));
    }

    [Fact]
    [Trait("AC", "AC-16.4")]
    public void A_read_confirmation_completes_without_an_attempt_and_is_not_repeated()
    {
        var row = NewRow();

        row.ConfirmRead(At);
        row.ConfirmRead(At.AddHours(1));

        Assert.Equal((0, At, HsCompletion.ReadConfirmed), (row.QuizAttempts, row.CompletedAt, row.Completion));
    }

    [Fact]
    [Trait("AC", "AC-16.3")]
    public void Scoring_passes_only_at_one_hundred_percent_and_names_the_wrong_questions_from_one()
    {
        var quiz = Quiz();

        var perfect = QuizScoring.Score(quiz, [1, 0, 3]).Value;
        var partly = QuizScoring.Score(quiz, [0, 0, 2]).Value;
        var none = QuizScoring.Score(quiz, [2, 1, 0]).Value;

        Assert.True(perfect.Passed);
        Assert.Equal((3, 3), (perfect.CorrectCount, perfect.QuestionCount));
        Assert.False(partly.Passed);
        Assert.Equal(1, partly.CorrectCount);
        Assert.Equal([1, 3], partly.WrongQuestionNumbers);
        Assert.Equal(0, none.CorrectCount);
        Assert.Equal([1, 2, 3], none.WrongQuestionNumbers);
    }

    [Theory]
    [Trait("AC", "AC-16.5")]
    [InlineData(new int[0])]
    [InlineData(new[] { 1, 0 })]
    [InlineData(new[] { 1, 0, 3, 0 })]
    [InlineData(new[] { 1, -1, 3 })]
    [InlineData(new[] { 1, 2, 3 })]
    [InlineData(new[] { 3, 0, 3 })]
    public void Scoring_refuses_a_missing_extra_or_out_of_range_answer(int[] answers)
    {
        var result = QuizScoring.Score(Quiz(), answers);

        Assert.Equal(InductionErrors.AnswersInvalid, result.Error);
    }

    [Theory]
    [Trait("AC", "AC-16.10")]
    [InlineData(CandidateStatus.Invited, "no_induction")]
    [InlineData(CandidateStatus.PendingReview, "no_induction")]
    [InlineData(CandidateStatus.ContractReady, "no_induction")]
    [InlineData(CandidateStatus.ReadyForActivation, "no_induction")]
    [InlineData(CandidateStatus.Active, "no_induction")]
    [InlineData(CandidateStatus.Rejected, "closed")]
    public void Only_a_signed_candidate_may_use_the_induction(CandidateStatus status, string reason)
    {
        Assert.Equal(reason, PortalAccess.InductionDenial(InStatus(status), Now)?.Code);
    }

    [Fact]
    [Trait("AC", "AC-16.10")]
    public void A_signed_candidate_is_open_until_the_link_expires_and_an_unknown_token_is_not_found()
    {
        var signed = InStatus(CandidateStatus.ContractSigned);

        Assert.Null(PortalAccess.InductionDenial(signed, Now));
        Assert.Equal(PortalErrors.Expired, PortalAccess.InductionDenial(signed, signed.TokenExpiresAt));
        Assert.Equal(PortalErrors.NotFound, PortalAccess.InductionDenial(null, Now));
        Assert.Equal("no_induction", PortalErrors.NoInduction.Code);
        Assert.Equal(ErrorKind.Forbidden, PortalErrors.NoInduction.Kind);
        Assert.Equal(ErrorKind.Validation, PortalErrors.InductionIncomplete.Kind);
    }

    [Fact]
    [Trait("AC", "AC-16.13")]
    public void The_acknowledgement_is_open_to_a_candidate_ready_for_activation_or_active_and_to_no_one_before()
    {
        Assert.Null(PortalAccess.HsAcknowledgementDenial(InStatus(CandidateStatus.ReadyForActivation), Now));
        Assert.Null(PortalAccess.HsAcknowledgementDenial(InStatus(CandidateStatus.Active), Now));
        Assert.Equal(PortalErrors.NoInduction, PortalAccess.HsAcknowledgementDenial(InStatus(CandidateStatus.ContractSigned), Now));
        Assert.Equal(PortalErrors.Closed, PortalAccess.HsAcknowledgementDenial(InStatus(CandidateStatus.Rejected), Now));
    }

    [Fact]
    [Trait("AC", "AC-16.8")]
    public void The_declaration_follows_the_agreement_signature_rules_and_names_its_own_missing_tick()
    {
        const string Legal = "Jane Mary Doe";
        var png = Convert.ToBase64String(PngKit.Png(20, 10, stroke: true));

        Assert.Equal(SignatureRules.DeclarationRequired, SignatureRules.Validate(new SignInductionRequest(false, null, Legal), Legal).Error);
        Assert.Equal(SignatureRules.SignatureRequired, SignatureRules.Validate(new SignInductionRequest(true, null, null), Legal).Error);
        Assert.Equal(SignatureRules.SignatureRequired, SignatureRules.Validate(new SignInductionRequest(true, png, Legal), Legal).Error);
        Assert.Equal(SignatureRules.TypedMismatch, SignatureRules.Validate(new SignInductionRequest(true, null, "Someone Else"), Legal).Error);
        Assert.Equal(SignatureMethod.Typed, SignatureRules.Validate(new SignInductionRequest(true, null, " jane  MARY doe "), Legal).Value.Method);
        Assert.Equal(SignatureMethod.Drawn, SignatureRules.Validate(new SignInductionRequest(true, png, null), Legal).Value.Method);
        Assert.Equal("declarationAccepted", SignatureRules.DeclarationRequired.Field);
    }

    [Fact]
    [Trait("AC", "AC-16.12")]
    public void A_candidate_job_has_a_candidate_and_no_employee_and_an_empty_id_is_refused()
    {
        var candidateId = Guid.NewGuid();

        var job = EmailOutboxItem.CreateForCandidate(EmailOutboxKind.OnboardingComplete, candidateId, At);

        Assert.Equal((candidateId, null, EmailOutboxStatus.Pending), (job.CandidateId, job.EmployeeId, job.Status));
        Assert.Throws<ArgumentException>(() => EmailOutboxItem.CreateForCandidate(EmailOutboxKind.OnboardingComplete, Guid.Empty, At));
    }
}
