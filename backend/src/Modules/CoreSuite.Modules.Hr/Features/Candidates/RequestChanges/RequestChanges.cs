using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.RequestChanges;

public sealed record RequestChangesRequest(string Reason);

public sealed class RequestChangesValidator : AbstractValidator<RequestChangesRequest>
{
    public RequestChangesValidator() => RuleFor(request => request.Reason).ReviewReason();
}

public sealed class RequestChangesHandler(CandidateReviewRunner review)
{
    /// <summary>PendingReview → Invited: the candidate may edit and submit again, with a fresh link expiry; the reason is shown to them.</summary>
    public Task<Result<CandidateDetail>> HandleAsync(Guid id, RequestChangesRequest request, CancellationToken ct) =>
        review.RunAsync(
            id,
            CandidateAuditActions.ChangesRequested,
            candidate => candidate.RequestChanges(request.Reason, DateTimeOffset.UtcNow),
            request.Reason,
            ct);
}
