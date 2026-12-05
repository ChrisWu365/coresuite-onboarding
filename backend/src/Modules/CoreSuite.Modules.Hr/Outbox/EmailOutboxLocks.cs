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
}
