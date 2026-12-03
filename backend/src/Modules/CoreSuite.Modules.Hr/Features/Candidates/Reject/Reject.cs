using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.Reject;

public sealed record RejectRequest(string Reason);

public sealed class RejectValidator : AbstractValidator<RejectRequest>
{
    public RejectValidator() => RuleFor(request => request.Reason).ReviewReason();
}

public sealed class RejectHandler(CandidateReviewRunner review)
{
    /// <summary>PendingReview → Rejected, which is final; the reason is kept on record.</summary>
    public Task<Result<CandidateDetail>> HandleAsync(Guid id, RejectRequest request, CancellationToken ct) =>
        review.RunAsync(id, CandidateAuditActions.Rejected, candidate => candidate.Reject(request.Reason), request.Reason, ct);
}
