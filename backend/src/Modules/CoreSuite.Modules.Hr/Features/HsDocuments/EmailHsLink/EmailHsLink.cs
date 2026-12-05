using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.EmailHsLink;

/// <summary>The queued email job.</summary>
/// <param name="JobId">The outbox job id; when a link email for this employee is already waiting, that one's id.</param>
public sealed record HsLinkEmailQueuedResponse(Guid JobId);

public sealed class EmailHsLinkHandler(HrDbContext db, ICurrentUser currentUser)
{
    /// <summary>Queues a link email for the sender (deduplicated per employee); the link is issued when it is sent.</summary>
    public async Task<Result<HsLinkEmailQueuedResponse>> HandleAsync(Guid employeeId, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.LockEmployeesForUseAsync([employeeId], ct);
        if (locked.Count == 0)
        {
            return Result.Failure<HsLinkEmailQueuedResponse>(EmployeeErrors.NotFound);
        }

        if (!HsAcknowledgement.IsEligible(locked[0].Status))
        {
            return Result.Failure<HsLinkEmailQueuedResponse>(HsDocumentErrors.LinkNotEligible);
        }

        var now = DateTimeOffset.UtcNow;
        var jobId = await db.QueueHsLinkAsync(employeeId, now, ct);
        db.AddEmployeeAction(employeeId, EmployeeAuditActions.HsLinkEmailQueued, actor, now, jobId.ToString());
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(new HsLinkEmailQueuedResponse(jobId));
    }
}
