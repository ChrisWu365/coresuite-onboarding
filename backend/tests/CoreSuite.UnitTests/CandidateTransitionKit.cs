using System.Reflection;
using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.UnitTests;

public static class CandidateTransitionKit
{
    /// <summary>
    /// Walks a new candidate to the given status through the public methods. <c>Draft</c> (never stored),
    /// <c>Active</c> has no way in yet (slice 17); it is set the way the data migration leaves such rows, through the private setter.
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
            default:
                candidate.Fill(CandidateTransitionTests.Now);
                typeof(Candidate).GetProperty(nameof(Candidate.Status), BindingFlags.Public | BindingFlags.Instance)!.SetValue(candidate, status);
                break;
        }

        Assert.Equal(status, candidate.Status);
        return candidate;
    }
}
