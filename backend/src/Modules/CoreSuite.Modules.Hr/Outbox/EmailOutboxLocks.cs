using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Outbox;

internal static class EmailOutboxLocks
{
    /// <summary>
    /// Claims the oldest due <c>Pending</c> job (<c>FOR UPDATE SKIP LOCKED</c>) for the caller's transaction, or returns
    /// null. A job another sender holds is skipped, never waited for, so two senders never send the same job twice.
    /// </summary>
    public static async Task<EmailOutboxItem?> ClaimDueEmailAsync(this HrDbContext db, DateTimeOffset now, CancellationToken ct) =>
        (await db.EmailOutbox.FromSql($"""
            SELECT * FROM hr.email_outbox
            WHERE status = 'Pending' AND next_attempt_at <= {now}
            ORDER BY next_attempt_at, id LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// Loads one job for a status change and locks it (<c>FOR UPDATE</c>) until the caller's transaction ends, so a retry
    /// and the sender (or a second retry) take turns. Null when it does not exist.
    /// </summary>
    public static async Task<EmailOutboxItem?> LockEmailOutboxItemAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        (await db.EmailOutbox.FromSql($"SELECT * FROM hr.email_outbox WHERE id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// Loads every <c>Failed</c> job and locks them (<c>FOR UPDATE</c>, id order so two retry-all requests never deadlock).
    /// </summary>
    public static async Task<List<EmailOutboxItem>> LockFailedEmailsAsync(this HrDbContext db, CancellationToken ct) =>
        await db.EmailOutbox.FromSql($"SELECT * FROM hr.email_outbox WHERE status = 'Failed' ORDER BY id FOR UPDATE").ToListAsync(ct);
}
