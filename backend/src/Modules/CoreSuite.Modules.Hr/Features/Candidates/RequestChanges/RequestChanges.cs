using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.RequestChanges;

public sealed record RequestChangesRequest(string Reason);

public sealed class RequestChangesValidator : AbstractValidator<RequestChangesRequest>
{
    public RequestChangesValidator() => RuleFor(request => request.Reason).ReviewReason();
}

public sealed class RequestChangesHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member, CandidateLinkService links)
{
    /// <summary>PendingReview to Invited: the candidate is emailed the reason and a new link; the old link stops working.</summary>
    public async Task<Result<RequestChangesResponse>> HandleAsync(Guid id, RequestChangesRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        Candidate? candidate;
        string token;

        // Locked for the decision: a second reviewer, or the candidate uploading through the link, waits and sees the new status.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            candidate = await db.LockCandidateByIdAsync(id, ct);
            if (candidate is null)
            {
                return Result.Failure<RequestChangesResponse>(CandidateErrors.NotFound);
            }

            var now = DateTimeOffset.UtcNow;
            var fromStatus = candidate.Status;
            token = candidate.RequestChanges(request.Reason, now);
            db.AddCandidateTransition(candidate, CandidateAuditActions.ChangesRequested, fromStatus, actor, now, request.Reason.Trim());
            // The link is returned to a member who holds all three groups: a view of them (AC-41.10), saved with the link.
            db.AddPersonalLinkView(currentUser, member, candidate.Id);
            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }

        // Emailed after the commit and outside the lock: a mail failure undoes nothing.
        var link = await links.SendNewLinkAsync(candidate, token, EmailTemplateKey.ChangesRequested, ct, candidate.ReviewNote);
        var detail = await db.LoadCandidateDetailAsync(id, DetailAccess.Of(member), ct);
        return Result.Success(new RequestChangesResponse(detail.Value, link));
    }
}
