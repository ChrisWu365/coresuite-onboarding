using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.GetCandidate;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>
/// The steps every review decision shares (start review, request changes, approve, reject): lock the candidate,
/// fire the transition, write its audit row in the same save, commit. Each slice says only which transition.
/// </summary>
public sealed class CandidateReviewRunner(HrDbContext db, ICurrentUser currentUser, GetCandidateHandler details)
{
    /// <param name="id">The candidate to move.</param>
    /// <param name="auditAction">One of <see cref="CandidateAuditActions"/>.</param>
    /// <param name="transition">The entity method that fires the state machine.</param>
    /// <param name="reason">The reviewer's reason, for the transitions that take one.</param>
    /// <param name="ct">Cancels the request up to the commit.</param>
    public async Task<Result<CandidateDetail>> RunAsync(
        Guid id, string auditAction, Action<Candidate> transition, string? reason, CancellationToken ct)
    {
        // The row is locked for the whole decision: a second reviewer, or the candidate submitting or uploading
        // through the link at the same moment, waits and then sees the new status. Without the lock two
        // decisions could both pass the state machine and the later save would silently overwrite the earlier.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var candidate = await db.LockCandidateByIdAsync(id, ct);
            if (candidate is null)
            {
                return Result.Failure<CandidateDetail>(CandidateErrors.NotFound);
            }

            var now = DateTimeOffset.UtcNow;
            // Read before firing: afterwards the entity only knows the new status.
            var fromStatus = candidate.Status;
            try
            {
                transition(candidate);
            }
            catch (DomainException exception)
            {
                // The state machine refused the move from the current status.
                return Result.Failure<CandidateDetail>(exception.Message);
            }

            db.AddCandidateTransition(
                candidate, auditAction, fromStatus, currentUser.RequireUserId(), now, reason?.Trim());
            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }

        // Read back as the detail endpoint does (history and documents included), after the lock is released.
        return await details.HandleAsync(id, ct);
    }
}

internal static class ReviewRules
{
    /// <summary>The reason of a request for changes or a rejection: it is shown to the candidate or kept on record.</summary>
    public static void ReviewReason<T>(this IRuleBuilderInitial<T, string> rule) => rule
        .NotEmpty().WithMessage("Reason is required.")
        .MaximumLength(Candidate.ReviewNoteMaxLength).WithMessage($"Reason must be at most {Candidate.ReviewNoteMaxLength} characters.");
}
