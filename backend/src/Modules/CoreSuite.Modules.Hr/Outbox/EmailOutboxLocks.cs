using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Outbox;

internal static class EmailOutboxLocks
{
    /// <summary>
    /// Claims up to <paramref name="limit"/> due <c>Pending</c> candidate jobs (<c>FOR UPDATE SKIP LOCKED</c>), oldest first, for the
    /// caller's transaction. A job another sender holds is skipped, never waited for, so two senders never send the same job twice.
    /// </summary>
    public static async Task<List<EmailOutboxItem>> ClaimDueCandidateEmailsAsync(
        this HrDbContext db, DateTimeOffset now, int limit, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"""
            SELECT * FROM hr.email_outbox
            WHERE tenant_id = {db.RequiredTenantId()} AND status = 'Pending' AND next_attempt_at <= {now} AND kind <> 'HsLink'
            ORDER BY next_attempt_at, id LIMIT {limit} FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);

    /// <summary>
    /// Claims those of the link jobs <paramref name="ids"/> that are still due and <c>Pending</c>, skipping any held by a request or
    /// another sender. Call after locking their employees: the sender must not wait for anything while it holds a link job.
    /// </summary>
    public static async Task<List<EmailOutboxItem>> ClaimLinkEmailsAsync(
        this HrDbContext db, Guid[] ids, DateTimeOffset now, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"""
            SELECT * FROM hr.email_outbox
            WHERE tenant_id = {db.RequiredTenantId()} AND id = ANY({ids}) AND status = 'Pending' AND next_attempt_at <= {now} AND kind = 'HsLink'
            ORDER BY next_attempt_at, id FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);

    /// <summary>
    /// One lock per tenant for queueing link emails, held to the end of the transaction. Every path that makes a link job
    /// <c>Pending</c>, or copies a link, takes it: two inserts into the unique index of pending jobs in different orders would
    /// deadlock, and a bulk run would not see a link copied meanwhile. Order: document, employees (or candidate), existing outbox
    /// rows, this lock, inserts. Whoever holds it never waits for an existing outbox row, an employee or a candidate.
    /// </summary>
    public static Task LockHsLinkQueueAsync(this HrDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({db.RequiredTenantId()} || ':hs-link-queue', 0))", ct);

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
    /// Lock order: employee first, then the jobs, and before the link queue lock. The sender also takes the employees first
    /// and never waits while it holds a link job, so waiting here cannot close a cycle.
    /// </summary>
    public static async Task<List<EmailOutboxItem>> LockHsLinkJobsToCancelAsync(this HrDbContext db, Guid employeeId, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"""
            SELECT * FROM hr.email_outbox
            WHERE tenant_id = {db.RequiredTenantId()} AND kind = 'HsLink' AND employee_id = {employeeId} AND status IN ('Pending', 'Failed')
            ORDER BY id FOR UPDATE
            """).ToListAsync(ct);

    /// <summary>
    /// The same jobs as <see cref="LockHsLinkJobsToCancelAsync"/>, for a caller that holds the link queue lock and so must not wait:
    /// <c>SKIP LOCKED</c>. It returns the rows the caller already holds and any queued since; one it skips is being sent right now.
    /// </summary>
    public static async Task<List<EmailOutboxItem>> LockQueuedHsLinkJobsAsync(this HrDbContext db, Guid employeeId, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"""
            SELECT * FROM hr.email_outbox
            WHERE tenant_id = {db.RequiredTenantId()} AND kind = 'HsLink' AND employee_id = {employeeId} AND status IN ('Pending', 'Failed')
            ORDER BY id FOR UPDATE SKIP LOCKED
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
