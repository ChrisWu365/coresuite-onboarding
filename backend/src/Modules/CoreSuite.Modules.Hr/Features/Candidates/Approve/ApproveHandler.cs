using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Candidates.Approve;

public sealed class ApproveHandler(CandidateReviewRunner review)
{
    /// <summary>PendingReview → Approved. Documents are never mandatory, so nothing else is checked.</summary>
    public Task<Result<CandidateDetail>> HandleAsync(Guid id, CancellationToken ct) =>
        review.RunAsync(id, CandidateAuditActions.Approved, candidate => candidate.Approve(), reason: null, ct);
}
