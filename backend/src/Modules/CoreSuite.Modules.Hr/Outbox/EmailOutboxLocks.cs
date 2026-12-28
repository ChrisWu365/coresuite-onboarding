using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Outbox;

internal static class EmailOutboxLocks
{
    /// <summary>
    /// Claims up to <paramref name="limit"/> of the oldest due <c>Pending</c> jobs (<c>FOR UPDATE SKIP LOCKED</c>) for the
    /// caller's transaction. A job another sender holds is skipped, never waited for, so two senders never send the same
    /// job twice.
    /// </summary>
    public static async Task<List<EmailOutboxItem>> ClaimDueEmailsAsync(this HrDbContext db, DateTimeOffset now, int limit, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"""
            SELECT * FROM hr.email_outbox
            WHERE tenant_id = {db.RequiredTenantId()} AND status = 'Pending' AND next_attempt_at <= {now}
            ORDER BY next_attempt_at, id LIMIT {limit} FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);

    /// <summary>
    /// Loads one job for a status change and locks it (<c>FOR UPDATE</c>) until the caller's transaction ends, so a retry
    /// and the sender (or a second retry) take turns. Null when it does not exist.
    /// </summary>
    public static async Task<EmailOutboxItem?> LockEmailOutboxItemAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        (await db.EmailOutbox.FromSql($"SELECT * FROM hr.email_outbox WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// Loads every <c>Failed</c> job and locks them (<c>FOR UPDATE</c>, id order so two retry-all requests never deadlock).
    /// </summary>
    public static async Task<List<EmailOutboxItem>> LockFailedEmailsAsync(this HrDbContext db, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"SELECT * FROM hr.email_outbox WHERE tenant_id = {db.RequiredTenantId()} AND status = 'Failed' ORDER BY id FOR UPDATE").ToListAsync(ct);

    /// <summary>
    /// Loads and locks (<c>FOR UPDATE</c>, id order) the employee's <c>Pending</c> and <c>Failed</c> H&amp;S link jobs so the
    /// caller can cancel them. It waits, never skips: a job the sender is emailing is waited for, and under READ COMMITTED
    /// the filter is re-checked after the wait, so a job just marked <c>Sent</c> drops out and the new link replaces it.
    /// Lock order: employee <c>FOR SHARE</c> first, then the jobs. The sender locks the job first and then takes the
    /// employee <c>FOR SHARE</c>; two share locks never conflict, so the two paths cannot deadlock.
    /// </summary>
    public static async Task<List<EmailOutboxItem>> LockHsLinkJobsToCancelAsync(this HrDbContext db, Guid employeeId, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"""
            SELECT * FROM hr.email_outbox
            WHERE tenant_id = {db.RequiredTenantId()} AND kind = 'HsLink' AND employee_id = {employeeId} AND status IN ('Pending', 'Failed')
            ORDER BY id FOR UPDATE
            """).ToListAsync(ct);

    /// <summary>
    /// Loads and locks (<c>FOR UPDATE</c>, id order) the candidate's <c>Pending</c> and <c>Failed</c> completion email jobs so a
    /// closing can cancel them. It waits for a sender or a retry that holds one, and a job just marked <c>Sent</c> then drops out.
    /// Call <b>before</b> locking the candidate: the sender locks the job first and then takes the candidate <c>FOR SHARE</c>.
    /// </summary>
    public static async Task<List<EmailOutboxItem>> LockCompletionJobsToCancelAsync(this HrDbContext db, Guid candidateId, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"""
            SELECT * FROM hr.email_outbox
            WHERE tenant_id = {db.RequiredTenantId()} AND kind = 'OnboardingComplete' AND candidate_id = {candidateId} AND status IN ('Pending', 'Failed')
            ORDER BY id FOR UPDATE
            """).ToListAsync(ct);

    /// <summary>
    /// The same jobs, for a caller that already holds the candidate: <c>SKIP LOCKED</c>, never waiting. A job it skips is held by
    /// the sender, who waits for the candidate and cancels the job when it sees <c>Closed</c>.
    /// </summary>
    public static async Task<List<EmailOutboxItem>> LockQueuedCompletionJobsAsync(this HrDbContext db, Guid candidateId, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"""
            SELECT * FROM hr.email_outbox
            WHERE tenant_id = {db.RequiredTenantId()} AND kind = 'OnboardingComplete' AND candidate_id = {candidateId} AND status IN ('Pending', 'Failed')
            ORDER BY id FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
}
