using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;

public sealed record CandidateSubmittedResponse(CandidateStatus Status, DateTimeOffset SubmittedAt);

/// <summary>
/// Submits what the wizard steps stored: the request has no body. The candidate is refused with a 400 naming the
/// first missing field while any step is incomplete, and the status stays as it was.
/// </summary>
public sealed class SubmitCandidateHandler(HrDbContext db)
{
    public async Task<Result<CandidateSubmittedResponse>> HandleAsync(string token, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.Denial(candidate, now) is { } denial)
        {
            return Result.Failure<CandidateSubmittedResponse>(denial);
        }

        // Read under the row lock: an upload of the proof takes the same lock, so it cannot slip in between.
        var hasDocument = await db.HasRightToWorkDocumentAsync(candidate!.Id, ct);
        var fromStatus = candidate.Status;
        try
        {
            // The entity checks completeness itself (naming the first missing field); the portal gate above has already
            // passed, so a refusal here can only be that.
            candidate.Submit(now, hasDocument);
        }
        catch (DomainException exception)
        {
            return Result.Failure<CandidateSubmittedResponse>(exception.Error);
        }

        db.AddCandidateTransition(candidate, CandidateAuditActions.Submitted, fromStatus, AuditLog.CandidateActor, now);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);

        return Result.Success(new CandidateSubmittedResponse(candidate.Status, candidate.SubmittedAt ?? now));
    }
}
