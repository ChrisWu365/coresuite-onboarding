using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>Queues jobs inside the caller's open transaction, so a job exists exactly when the change that asked for it commits.</summary>
internal static class EmailOutboxQueue
{
    /// <summary>
    /// Queues one <c>HsLink</c> job per employee, set-based like the assignment rows (an "assign to all" covers the
    /// whole workforce). An employee who already has a pending job is skipped by the partial unique index
    /// (<c>ON CONFLICT DO NOTHING</c>). Takes the link queue lock. Returns the jobs that were really added.
    /// </summary>
    public static async Task<List<QueuedHsLink>> QueueHsLinksAsync(
        this HrDbContext db, IReadOnlyCollection<Guid> employeeIds, DateTimeOffset now, CancellationToken ct)
    {
        if (employeeIds.Count == 0)
        {
            return [];
        }

        await db.LockHsLinkQueueAsync(ct);
        var jobs = employeeIds.Order().Select(id => EmailOutboxItem.Create(EmailOutboxKind.HsLink, id, now)).ToList();
        var ids = jobs.Select(job => job.Id).ToArray();
        var employees = jobs.Select(job => job.EmployeeId!.Value).ToArray();
        var first = jobs[0];
        return await db.Database.SqlQuery<QueuedHsLink>($"""
            INSERT INTO hr.email_outbox (id, tenant_id, kind, employee_id, status, attempts, next_attempt_at, created_at)
            SELECT row.id, {db.RequiredTenantId()}, {first.Kind.ToString()}, row.employee_id, {first.Status.ToString()}, 0, {first.NextAttemptAt}, {first.CreatedAt}
            FROM unnest({ids}, {employees}) AS row(id, employee_id)
            ON CONFLICT (kind, employee_id) WHERE status = 'Pending' DO NOTHING
            RETURNING id AS "Id", employee_id AS "EmployeeId"
            """).ToListAsync(ct);
    }

    /// <summary>
    /// Queues the completion email of a candidate in the caller's transaction (saved with its change). The partial unique
    /// index allows one pending job per candidate; the sign handler queues it once, under the candidate's row lock.
    /// </summary>
    public static void QueueOnboardingComplete(this HrDbContext db, Guid candidateId, DateTimeOffset now) =>
        db.EmailOutbox.Add(EmailOutboxItem.CreateForCandidate(EmailOutboxKind.OnboardingComplete, candidateId, now));

    /// <summary>
    /// Queues one <c>HsLink</c> job for an employee, or returns the id of the one already pending. The pending job is locked first,
    /// without the link queue lock: a sender that is just finishing it is waited for, and a job it sent drops out. The caller has
    /// share-locked the employee.
    /// </summary>
    public static async Task<Guid> QueueHsLinkAsync(this HrDbContext db, Guid employeeId, DateTimeOffset now, CancellationToken ct)
    {
        var waiting = await db.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM hr.email_outbox
            WHERE tenant_id = {db.RequiredTenantId()} AND kind = 'HsLink' AND employee_id = {employeeId} AND status = 'Pending' FOR UPDATE
            """).ToListAsync(ct);
        if (waiting.Count > 0)
        {
            return waiting[0];
        }

        await db.LockHsLinkQueueAsync(ct);
        // Twice at most: a job queued since the read above can be sent between the conflict and the read of its id.
        return await db.InsertOrReadPendingAsync(employeeId, now, ct)
            ?? await db.InsertOrReadPendingAsync(employeeId, now, ct)
            ?? throw new InvalidOperationException("The H&S link email job could not be queued.");
    }

    private static async Task<Guid?> InsertOrReadPendingAsync(this HrDbContext db, Guid employeeId, DateTimeOffset now, CancellationToken ct)
    {
        var job = EmailOutboxItem.Create(EmailOutboxKind.HsLink, employeeId, now);
        var added = await db.Database.SqlQuery<Guid>($"""
            INSERT INTO hr.email_outbox (id, tenant_id, kind, employee_id, status, attempts, next_attempt_at, created_at)
            VALUES ({job.Id}, {db.RequiredTenantId()}, {job.Kind.ToString()}, {employeeId}, {job.Status.ToString()}, 0, {job.NextAttemptAt}, {job.CreatedAt})
            ON CONFLICT (kind, employee_id) WHERE status = 'Pending' DO NOTHING
            RETURNING id AS "Value"
            """).ToListAsync(ct);
        if (added.Count > 0)
        {
            return added[0];
        }

        // No row lock: the queue lock is held, so this must not wait for the sender.
        var pending = await db.EmailOutbox.AsNoTracking()
            .Where(row => row.Kind == EmailOutboxKind.HsLink && row.EmployeeId == employeeId && row.Status == EmailOutboxStatus.Pending)
            .Select(row => (Guid?)row.Id)
            .ToListAsync(ct);
        return pending.SingleOrDefault();
    }
}

/// <summary>A link job that was added.</summary>
internal sealed record QueuedHsLink(Guid Id, Guid EmployeeId);
