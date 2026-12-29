using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.EmailOutbox.RetryFailedEmails;

public sealed class RetryFailedEmailsHandler(HrDbContext db, ICurrentUser currentUser)
{
    /// <summary>
    /// Retries the newest <c>Failed</c> job of every (kind, employee) that has no pending job. An older failure of the same
    /// pair stays failed: retrying both would queue two emails to one person.
    /// </summary>
    public async Task<Result<RetryFailedEmailsResponse>> HandleAsync(CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var failed = await db.LockFailedEmailsAsync(ct);
        // After the rows (whoever holds the queue lock never waits for a job), and before the read of the pending jobs: retried
        // link jobs become Pending, in an order of their own.
        await db.LockHsLinkQueueAsync(ct);
        var recipientIds = failed.Select(RecipientOf).Distinct().ToArray();
        var pending = (await db.EmailOutbox.AsNoTracking()
            .Where(job => job.Status == EmailOutboxStatus.Pending
                && (recipientIds.Contains(job.EmployeeId!.Value) || recipientIds.Contains(job.CandidateId!.Value)))
            .Select(job => new { job.Kind, job.EmployeeId, job.CandidateId }).ToListAsync(ct))
            .Select(job => (job.Kind, job.EmployeeId ?? job.CandidateId!.Value)).ToHashSet();

        var now = DateTimeOffset.UtcNow;
        var newestFirst = failed.OrderByDescending(job => job.CreatedAt).ThenByDescending(job => job.Id);
        var retried = new List<EmailOutboxItem>();
        foreach (var job in newestFirst)
        {
            // Add returns false for a pair already seen: the newest failure of it went first.
            if (!pending.Add((job.Kind, RecipientOf(job))))
            {
                continue;
            }

            job.Retry(now);
            retried.Add(job);
        }

        await db.InsertAuditLogsAsync([.. retried.Select(job => AuditOf(job, actor, now))], ct);

        // A queue insert that wins the partial unique index after the read above fails the whole request: nothing changes.
        if (await db.SaveRetriesAsync(ct) is { } conflict)
        {
            return Result.Failure<RetryFailedEmailsResponse>(conflict);
        }

        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(new RetryFailedEmailsResponse(retried.Count, failed.Count - retried.Count));
    }

    // Set-based like the assignment audit rows; the status change itself still goes through EmailOutboxItem.Retry.
    private static AuditLog AuditOf(EmailOutboxItem job, string actor, DateTimeOffset now) => job.EmployeeId is { } employeeId
        ? new(AuditLog.EmployeeEntity, employeeId, EmployeeAuditActions.HsLinkEmailRetried, null, null, job.Id.ToString(), actor, now)
        : new(AuditLog.CandidateEntity, job.CandidateId!.Value, CandidateAuditActions.EmailRetried, null, null, job.Id.ToString(), actor, now);

    // The pending slot is per (kind, recipient); a job has exactly one of the two ids.
    private static Guid RecipientOf(EmailOutboxItem job) => job.EmployeeId ?? job.CandidateId!.Value;
}
