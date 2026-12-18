using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.RegenerateLink;

public sealed record RegenerateLinkRequest(bool SendEmail = false);

/// <summary>Nothing to check: a missing flag means "do not email". Registered because every request has a validator.</summary>
public sealed class RegenerateLinkValidator : AbstractValidator<RegenerateLinkRequest>;

public sealed class RegenerateLinkHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member, CandidateLinkService links)
{
    public async Task<Result<CandidateLinkResponse>> HandleAsync(Guid id, RegenerateLinkRequest request, CancellationToken ct)
    {
        Candidate? candidate;
        string token;
        // The row is locked while the link is replaced: a candidate submitting with the old link at the same
        // moment either finishes first (then there is no link to issue) or finds the old link dead. Without the
        // lock both could succeed and leave a submitted candidate holding a fresh link.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            candidate = await db.LockCandidateByIdAsync(id, ct);
            if (candidate is null)
            {
                return Result.Failure<CandidateLinkResponse>(CandidateErrors.NotFound);
            }

            var now = DateTimeOffset.UtcNow;
            token = candidate.RegenerateToken(now);

            db.AddCandidateAction(candidate, CandidateAuditActions.LinkRegenerated, currentUser.RequireUserId(), now);
            db.AddPersonalLinkView(currentUser, member, candidate.Id);
            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }

        // Emailed only after the commit, and outside the transaction: a slow mail server must not hold the row lock.
        return Result.Success(await links.BuildAsync(candidate, token, request.SendEmail, ct));
    }
}
