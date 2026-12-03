using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Candidates.StartReview;

public sealed class StartReviewHandler(CandidateReviewRunner review)
{
    /// <summary>Submitted → PendingReview: a reviewer has picked the submission up.</summary>
    public Task<Result<CandidateDetail>> HandleAsync(Guid id, CancellationToken ct) =>
        review.RunAsync(id, CandidateAuditActions.ReviewStarted, candidate => candidate.StartReview(), reason: null, ct);
}
