using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

/// <summary>When an administrator may add a document to a candidate. The "converted" half needs a stored row and is tested against the database.</summary>
public class CandidateDocumentGuardTests
{
    [Theory]
    [InlineData(CandidateStatus.Invited)]
    public void An_administrator_cannot_add_documents_while_the_candidate_is_editing(CandidateStatus status)
    {
        var candidate = InStatus(status);

        var exception = Assert.Throws<DomainException>(candidate.EnsureAcceptsAdminDocuments);

        Assert.Equal($"Documents can be added only after the candidate has submitted; the status is \"{TransitionRefusal.InWords(status)}\".", exception.Message);
        Assert.Equal(status, candidate.Status);
    }

    [Theory]
    [InlineData(CandidateStatus.DetailsSubmitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ContractReady)]
    [InlineData(CandidateStatus.ReadyForActivation)]
    [InlineData(CandidateStatus.Closed)]
    public void An_administrator_can_add_documents_once_the_candidate_has_submitted(CandidateStatus status)
    {
        var candidate = InStatus(status);

        candidate.EnsureAcceptsAdminDocuments();

        Assert.Null(candidate.ConvertedEmployeeId);
        Assert.Equal(status, candidate.Status);
    }
}
