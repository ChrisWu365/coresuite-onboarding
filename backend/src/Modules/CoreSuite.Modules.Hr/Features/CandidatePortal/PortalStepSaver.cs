using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

/// <summary>
/// The part every wizard step save shares: lock the candidate by link, refuse when the portal may not be used (404 /
/// 403 expired / 403 locked), let the step change the entity, save and commit. Saving a step is not a status change, but
/// it leaves one audit row naming the step (never a value), so a later change of bank or IRD details after a review
/// is traceable. The row lock serializes two saves, an upload and a submit of one candidate.
/// </summary>
public sealed class PortalStepSaver(HrDbContext db)
{
    public async Task<Result<StepSavedResponse>> SaveAsync(
        string token, OnboardingStep step, Action<Candidate, DateTimeOffset> apply, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.Denial(candidate, now) is { } denial)
        {
            return Result.Failure<StepSavedResponse>(denial);
        }

        apply(candidate!, now);
        db.AddCandidateAction(candidate!, CandidateAuditActions.StepSaved, AuditLog.CandidateActor, now, step.ToString());
        await db.SaveChangesAsync(ct);
        var hasDocument = await db.HasRightToWorkDocumentAsync(candidate!.Id, ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(new StepSavedResponse(candidate.CompletedSteps(hasDocument, now)));
    }
}
