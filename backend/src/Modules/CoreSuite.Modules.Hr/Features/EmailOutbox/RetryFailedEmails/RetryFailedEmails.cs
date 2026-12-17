using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Hr.Tenancy;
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

        await InsertAuditLogsAsync(retried, actor, now, ct);

        // A queue insert that wins the partial unique index after the read above fails the whole request: nothing changes.
        if (await db.SaveRetriesAsync(ct) is { } conflict)
        {
            return Result.Failure<RetryFailedEmailsResponse>(conflict);
        }

        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(new RetryFailedEmailsResponse(retried.Count, failed.Count - retried.Count));
    }

    // Set-based like the assignment audit rows (EF tracking of tens of thousands of rows is slow); the status change itself
    // still goes through EmailOutboxItem.Retry. Runs in the caller's transaction, so a failed save rolls it back.
    private async Task InsertAuditLogsAsync(List<EmailOutboxItem> retried, string actor, DateTimeOffset now, CancellationToken ct)
    {
        await InsertAsync(retried.Where(job => job.EmployeeId is not null).ToList(), AuditLog.EmployeeEntity, EmployeeAuditActions.HsLinkEmailRetried, actor, now, ct);
        await InsertAsync(retried.Where(job => job.CandidateId is not null).ToList(), AuditLog.CandidateEntity, CandidateAuditActions.EmailRetried, actor, now, ct);
    }

    private async Task InsertAsync(List<EmailOutboxItem> jobs, string entityType, string action, string actor, DateTimeOffset now, CancellationToken ct)
    {
        if (jobs.Count == 0)
        {
            return;
        }

        var ids = jobs.Select(_ => Guid.CreateVersion7()).ToArray();
        var recipients = jobs.Select(RecipientOf).ToArray();
        var details = jobs.Select(job => job.Id.ToString()).ToArray();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.audit_logs (id, tenant_id, entity_type, entity_id, action, reason, actor, occurred_at)
            SELECT row.id, {db.RequiredTenantId()}, {entityType}, row.entity_id, {action}, row.detail, {actor}, {now}
            FROM unnest({ids}, {recipients}, {details}) AS row(id, entity_id, detail)
            """, ct);
    }

    // The pending slot is per (kind, recipient); a job has exactly one of the two ids.
    private static Guid RecipientOf(EmailOutboxItem job) => job.EmployeeId ?? job.CandidateId!.Value;
}
