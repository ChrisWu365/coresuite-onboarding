using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.RegenerateHsLink;

/// <summary>A new H&amp;S link, returned once for copying.</summary>
/// <param name="Url">The personal link; it is not stored and cannot be shown again.</param>
/// <param name="ExpiresAt">When the link stops working (UTC).</param>
public sealed record HsLinkResponse(string Url, DateTimeOffset ExpiresAt);

public sealed class RegenerateHsLinkHandler(HrDbContext db, ICurrentUser currentUser, HsLinkService links)
{
    /// <summary>
    /// Issues a new link now; the employee's previous link, emailed or copied, stops working. Their <c>Pending</c> and
    /// <c>Failed</c> link emails are cancelled in the same transaction, so a later send cannot replace the copied link.
    /// </summary>
    public async Task<Result<HsLinkResponse>> HandleAsync(Guid employeeId, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Share lock: the employee cannot leave the eligible statuses before the new link is committed.
        var locked = await db.LockEmployeesForUseAsync([employeeId], ct);
        if (locked.Count == 0)
        {
            return Result.Failure<HsLinkResponse>(EmployeeErrors.NotFound);
        }

        if (!HsAcknowledgement.IsEligible(locked[0].Status))
        {
            return Result.Failure<HsLinkResponse>(HsDocumentErrors.LinkNotEligible);
        }

        // Waits for a job the sender is emailing, before the queue lock: whoever holds that lock never waits for a job.
        await db.LockHsLinkJobsToCancelAsync(employeeId, ct);
        // A bulk run reads "got a link today" under this lock, so it cannot email over the link issued here.
        await db.LockHsLinkQueueAsync(ct);
        // Once more for jobs queued meanwhile. One the sender has claimed by now is skipped: it keeps the newer link issued here.
        var jobs = await db.LockQueuedHsLinkJobsAsync(employeeId, ct);
        // Taken after that read, so it is later than the links of a sender that claimed a skipped job.
        var now = DateTimeOffset.UtcNow;
        foreach (var job in jobs)
        {
            job.Cancel(now);
            db.AddEmployeeAction(employeeId, EmployeeAuditActions.HsLinkEmailCancelled, actor, now, job.Id.ToString());
        }

        var link = await links.IssueAsync(employeeId, now, ct);
        db.AddEmployeeAction(employeeId, EmployeeAuditActions.HsLinkRegenerated, actor, now);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(new HsLinkResponse(link.Url, link.ExpiresAt));
    }
}
