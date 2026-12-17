using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>Queues jobs inside the caller's open transaction, so a job exists exactly when the change that asked for it commits.</summary>
internal static class EmailOutboxQueue
{
    /// <summary>
    /// Queues one <c>HsLink</c> job per employee, set-based like the assignment rows (an "assign to all" covers the
    /// whole workforce). An employee who already has a pending job is skipped by the partial unique index
    /// (<c>ON CONFLICT DO NOTHING</c>). Returns how many jobs were added.
    /// </summary>
    public static async Task<int> QueueHsLinksAsync(
        this HrDbContext db, IReadOnlyCollection<Guid> employeeIds, DateTimeOffset now, CancellationToken ct)
    {
        if (employeeIds.Count == 0)
        {
            return 0;
        }

        var jobs = employeeIds.Select(id => EmailOutboxItem.Create(EmailOutboxKind.HsLink, id, now)).ToList();
        var ids = jobs.Select(job => job.Id).ToArray();
        var employees = jobs.Select(job => job.EmployeeId!.Value).ToArray();
        var first = jobs[0];
        return await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.email_outbox (id, tenant_id, kind, employee_id, status, attempts, next_attempt_at, created_at)
            SELECT row.id, {db.RequiredTenantId()}, {first.Kind.ToString()}, row.employee_id, {first.Status.ToString()}, 0, {first.NextAttemptAt}, {first.CreatedAt}
            FROM unnest({ids}, {employees}) AS row(id, employee_id)
            ON CONFLICT (kind, employee_id) WHERE status = 'Pending' DO NOTHING
            """, ct);
    }

    /// <summary>
    /// Queues the completion email of a candidate in the caller's transaction (saved with its change). The partial unique
    /// index allows one pending job per candidate; the sign handler queues it once, under the candidate's row lock.
    /// </summary>
    public static void QueueOnboardingComplete(this HrDbContext db, Guid candidateId, DateTimeOffset now) =>
        db.EmailOutbox.Add(EmailOutboxItem.CreateForCandidate(EmailOutboxKind.OnboardingComplete, candidateId, now));

    /// <summary>
    /// Queues one <c>HsLink</c> job for an employee, or returns the id of the one already pending. A single upsert, so a
    /// sender that is just finishing the pending job is waited for and the answer is never a job that is already <c>Sent</c>.
    /// </summary>
    public static async Task<Guid> QueueHsLinkAsync(this HrDbContext db, Guid employeeId, DateTimeOffset now, CancellationToken ct)
    {
        var job = EmailOutboxItem.Create(EmailOutboxKind.HsLink, employeeId, now);
        var rows = await db.Database.SqlQuery<Guid>($"""
            INSERT INTO hr.email_outbox (id, tenant_id, kind, employee_id, status, attempts, next_attempt_at, created_at)
            VALUES ({job.Id}, {db.RequiredTenantId()}, {job.Kind.ToString()}, {employeeId}, {job.Status.ToString()}, 0, {job.NextAttemptAt}, {job.CreatedAt})
            ON CONFLICT (kind, employee_id) WHERE status = 'Pending' DO UPDATE SET kind = EXCLUDED.kind WHERE hr.email_outbox.tenant_id = EXCLUDED.tenant_id
            RETURNING id AS "Value"
            """).ToListAsync(ct);
        return rows.Single();
    }
}
