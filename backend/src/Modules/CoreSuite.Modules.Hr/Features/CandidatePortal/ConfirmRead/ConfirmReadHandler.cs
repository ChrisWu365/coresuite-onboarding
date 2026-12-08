using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.ConfirmRead;

/// <summary>Completes a locked version that has no quiz (published before Slice 15) once the candidate confirms they read it.</summary>
public sealed class ConfirmReadHandler(HrDbContext db)
{
    public async Task<Result<InductionItem>> HandleAsync(string token, Guid versionId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.InductionDenial(candidate, now) is { } denial)
        {
            return Result.Failure<InductionItem>(denial);
        }

        var row = await db.FindLockedAsync(candidate!.Id, versionId, track: true, ct);
        if (row is null)
        {
            return Result.Failure<InductionItem>(PortalErrors.VersionNotFound);
        }

        // A quiz cannot be skipped by confirming the read (AC-16.5).
        if (row.Version.Quiz is not null)
        {
            return Result.Failure<InductionItem>(InductionErrors.HasQuiz);
        }

        if (!row.Locked.IsCompleted)
        {
            row.Locked.ConfirmRead(now);
            db.AddCandidateAction(
                candidate, CandidateAuditActions.HsReadConfirmed, AuditLog.CandidateActor, now, $"{row.Version.HsDocumentId} v{row.Version.Version}");
            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }

        return Result.Success(row.ToItem());
    }
}
