using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using CoreSuite.Modules.Hr.HsDocuments;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

/// <summary>The pure rules of the bulk activation (AC-62.7, 62.8, 62.18).</summary>
public class ActivationCheckTests
{
    private static readonly DateOnly Today = WorkCalendar.Today(CandidateTransitionTests.Now);

    private static readonly HsQuiz Quiz = HsQuiz.Create(
        Enumerable.Range(1, 3).Select(number => new HsQuizQuestion($"Question {number}?", ["Yes", "No"], 0)).ToList()).Value;

    [Fact]
    [Trait("AC", "AC-62.7")]
    public void The_refusal_names_the_first_rule_that_fails_and_activate_throws_it()
    {
        var ready = InStatus(CandidateStatus.ReadyForActivation);
        Assert.Null(ready.ActivationRefusal(Today));

        var waiting = InStatus(CandidateStatus.PendingReview);
        var refusal = waiting.ActivationRefusal(Today);
        Assert.NotNull(refusal);
        Assert.Equal(refusal, Assert.Throws<CoreSuite.SharedKernel.DomainException>(() => waiting.Activate(Today)).Error);

        ready.Activate(Today);
        Assert.Equal(Candidate.AlreadyConverted, ready.ActivationRefusal(Today));
    }

    [Fact]
    [Trait("AC", "AC-62.8")]
    public void The_first_who_can_be_activated_takes_the_address_and_the_emails_of_those_are_counted()
    {
        static CheckedCandidate Person(string name, string email, bool needsEmail, CoreSuite.SharedKernel.Error? refusal = null) =>
            new(Guid.NewGuid(), name, refusal, email, needsEmail);
        var unknown = Guid.NewGuid();

        var result = ActivationCheck.Decide(
            [
                Person("Abe", "one", true, Candidate.AlreadyConverted),
                Person("Bea", "one", true), Person("Cal", "one", true), Person("Dee", "employed", true), Person("Eve", "two", false),
            ],
            new HashSet<string> { "employed" },
            [unknown]);

        Assert.Equal(
            [
                ActivationOutcome.AlreadyActivated, ActivationOutcome.Done, ActivationOutcome.SameEmail, ActivationOutcome.EmailTaken,
                ActivationOutcome.Done, ActivationOutcome.NotFound,
            ],
            result.People.Select(person => person.Outcome));
        Assert.Equal((2, 1), (result.DoneCount, result.EmailCount));
        Assert.Equal(new BulkActivationPerson(unknown, null, ActivationOutcome.NotFound), result.People[^1]);
    }

    [Fact]
    [Trait("AC", "AC-62.18")]
    public void A_mandatory_document_is_missing_unless_its_current_version_was_completed()
    {
        static HsDocument Document(bool mandatory) => HsDocument.Create(
            "Title", null, mandatory, Guid.NewGuid(), mandatory ? Quiz : null, HsSourceFormat.Pdf, DateTimeOffset.UtcNow).Document;
        var done = Document(true);
        var missing = Document(true);
        var optional = Document(false);
        var inactive = Document(true);
        inactive.Deactivate();

        var found = MandatoryHs.Missing(
            [done, missing, optional, inactive], new HashSet<(Guid, int)> { (done.Id, 1), (missing.Id, 2) });

        Assert.Equal([missing.Id], found.Select(document => document.Id));
    }

    [Fact]
    [Trait("AC", "AC-62.7")]
    public void Every_refusal_the_activation_can_return_has_its_outcome_and_an_unknown_code_throws()
    {
        var notReady = InStatus(CandidateStatus.PendingReview).ActivationRefusal(Today)!;
        CoreSuite.SharedKernel.Error[] refusals =
        [
            CandidateErrors.NotFound, Candidate.AlreadyConverted, Candidate.RightToWorkExpired,
            CandidateErrors.EmployeeEmailTaken, CandidateErrors.FormerEmployeeRehired, notReady,
        ];

        Assert.Equal(
            [
                ActivationOutcome.NotFound, ActivationOutcome.AlreadyActivated, ActivationOutcome.VisaExpired,
                ActivationOutcome.EmailTaken, ActivationOutcome.AlreadyRehired, ActivationOutcome.NotReady,
            ],
            refusals.Select(ActivationOutcomes.Of));
        Assert.Throws<InvalidOperationException>(() => ActivationOutcomes.Of(notReady with { Code = "something_new" }));
    }
}
