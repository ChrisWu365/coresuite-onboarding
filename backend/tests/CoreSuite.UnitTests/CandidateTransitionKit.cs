using CoreSuite.Modules.Hr.Candidates;
using System.Reflection;
using CoreSuite.Modules.Hr;

namespace CoreSuite.UnitTests;

public static class CandidateTransitionKit
{
    /// <summary>
    /// Walks a new candidate to the given status through the public methods; <c>Active</c> is reached by the real activation.
    /// Only <c>Draft</c> (never stored, no method leads to it) is set through the private setter.
    /// </summary>
    public static Candidate InStatus(CandidateStatus status)
    {
        var candidate = CandidateTransitionTests.NewCandidate(review: status is CandidateStatus.PendingReview or CandidateStatus.Rejected);
        switch (status)
        {
            case CandidateStatus.Invited:
                break;
            case CandidateStatus.DetailsSubmitted:
            case CandidateStatus.PendingReview:
                candidate.FillAndSubmit(CandidateTransitionTests.Now);
                break;
            case CandidateStatus.ContractReady:
                candidate.FillAndSubmit(CandidateTransitionTests.Now);
                candidate.AgreementGeneratedOnSubmit();
                break;
            case CandidateStatus.ContractSigned:
                candidate.FillAndSubmit(CandidateTransitionTests.Now);
                candidate.AgreementGeneratedOnSubmit();
                candidate.SignAgreement();
                break;
            case CandidateStatus.ReadyForActivation:
                candidate.FillAndSubmit(CandidateTransitionTests.Now);
                candidate.AgreementGeneratedOnSubmit();
                candidate.SignAgreement();
                candidate.CompleteInduction();
                break;
            case CandidateStatus.Rejected:
                candidate.FillAndSubmit(CandidateTransitionTests.Now);
                candidate.Reject("Not suitable.");
                break;
            case CandidateStatus.Active:
                candidate.FillAndSubmit(CandidateTransitionTests.Now);
                candidate.AgreementGeneratedOnSubmit();
                candidate.SignAgreement();
                candidate.CompleteInduction();
                candidate.Activate(WorkCalendar.Today(CandidateTransitionTests.Now));
                break;
            default:
                // Draft exists only while the entity is being created (Create fires Invite at once), so no method leads back to it.
                Assert.Equal(CandidateStatus.Draft, status);
                typeof(Candidate).GetProperty(nameof(Candidate.Status), BindingFlags.Public | BindingFlags.Instance)!.SetValue(candidate, status);
                break;
        }

        Assert.Equal(status, candidate.Status);
        return candidate;
    }
}
