using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;

/// <summary>The candidate after submitting: <c>ContractReady</c> when the agreement was generated, <c>PendingReview</c> when HR reviews first.</summary>
public sealed record CandidateSubmittedResponse(CandidateStatus Status, DateTimeOffset SubmittedAt);

/// <summary>
/// Submits what the wizard steps stored: the request has no body. The candidate is refused with a 400 naming the
/// first missing field while any step is incomplete, and the status stays as it was. Without a review the agreement is
/// generated in the same transaction (a converter failure answers 502 and changes nothing).
/// </summary>
public sealed class SubmitCandidateHandler(HrDbContext db, AgreementGenerator generator)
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

        // Two rows: the details were submitted, then the candidate went on to review or to the agreement (a microsecond
        // apart, so the history order is the order they happened in).
        db.AddCandidateStep(candidate, CandidateAuditActions.Submitted, CandidateStatus.Invited, CandidateStatus.DetailsSubmitted, AuditLog.CandidateActor, now);
        if (candidate.Status == CandidateStatus.PendingReview)
        {
            db.AddCandidateStep(
                candidate, CandidateAuditActions.ReviewRequested, CandidateStatus.DetailsSubmitted, CandidateStatus.PendingReview, AuditLog.CandidateActor,
                now.AddTicks(TimeSpan.TicksPerMicrosecond));
            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }
        else
        {
            var generation = await generator.GenerateAsync(
                transaction, candidate, AuditLog.CandidateActor, now, CandidateAuditActions.AgreementGenerated, auditReason: null, ct);
            if (generation.IsFailure)
            {
                return Result.Failure<CandidateSubmittedResponse>(generation.Error);
            }
        }

        return Result.Success(new CandidateSubmittedResponse(candidate.Status, candidate.SubmittedAt ?? now));
    }
}
