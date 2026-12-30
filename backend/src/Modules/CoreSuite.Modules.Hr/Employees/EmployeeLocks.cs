using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// Loads an employee for a change and locks its row (<c>SELECT … FOR UPDATE</c>) until the caller's transaction
/// ends, so two changes to the same employee run one after the other instead of overwriting each other
/// unnoticed; call inside a transaction. <c>xmin</c> is selected by name because <c>SELECT *</c> leaves out system columns.
/// </summary>
internal static class EmployeeLocks
{
    public static async Task<Employee?> LockEmployeeByIdAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        // Materialized before SingleOrDefault so the statement runs as written: composing over it would wrap it in a subquery.
        (await db.Employees.FromSql($"SELECT *, xmin FROM hr.employees WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// Many people for a new site assignment, in id order. <c>FOR NO KEY UPDATE</c>: the key does not change, so foreign-key checks
    /// are not blocked, and it still excludes the single assignment's and the offboarding's <c>FOR UPDATE</c>.
    /// </summary>
    public static Task LockEmployeesForAssignmentAsync(this HrDbContext db, Guid[] ids, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT id FROM hr.employees WHERE tenant_id = {db.RequiredTenantId()} AND id = ANY({ids}) ORDER BY id FOR NO KEY UPDATE", ct);
}

/// <summary>An employee's id and status as read under a share lock.</summary>
internal sealed record LockedEmployee(Guid Id, LifecycleStatus Status);

internal static class EmployeeShareLocks
{
    /// <summary>
    /// Shared (<c>FOR SHARE</c>) in id order: the employees must not change (for example leave the eligible statuses)
    /// while the caller relies on them. Shares do not wait for each other, only for a change of the employee, and the
    /// fixed order keeps two such callers from deadlocking. Ids that do not exist are simply missing from the result.
    /// The caller has already locked its parent row (document -> employees).
    /// The email sender takes this before it claims a link job, so it never waits for an employee while it holds one.
    /// </summary>
    public static async Task<List<LockedEmployee>> LockEmployeesForUseAsync(
        this HrDbContext db, Guid[] ids, CancellationToken ct)
    {
        var rows = await db.Database.SqlQuery<LockedEmployeeRow>($"""
            SELECT id AS "Id", lifecycle_status AS "Status" FROM hr.employees WHERE tenant_id = {db.RequiredTenantId()} AND id = ANY({ids}) ORDER BY id FOR SHARE
            """).ToListAsync(ct);
        var locked = rows.Select(row => new LockedEmployee(row.Id, Enum.Parse<LifecycleStatus>(row.Status))).ToList();
        if (!db.IsSiteLimited())
        {
            return locked;
        }

        var assigned = await db.LockAssignmentsForUseAsync(ids, ct);
        return [.. locked.Where(employee => assigned.Contains(employee.Id))];
    }

    /// <summary>
    /// <c>FOR KEY SHARE</c> on the ended record an activation is about to continue: an edit or offboarding of it (<c>FOR UPDATE</c>)
    /// waits, or is waited for. The conditions are repeated in the statement, so a record that changed meanwhile answers false.
    /// </summary>
    public static async Task<bool> LockFormerEmployeeForLinkAsync(
        this HrDbContext db, Guid id, string emailFingerprint, CancellationToken ct) =>
        (await db.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM hr.employees
            WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} AND email_fingerprint = {emailFingerprint} AND lifecycle_status = 'Inactive'
            FOR KEY SHARE
            """).ToListAsync(ct)).Count > 0;

    // Deactivating a site ends assignments without locking the employees, so a limited member also holds the assignments that
    // make these people theirs, after the employees and in id order, and keeps only the people who still have one (AC-55.28).
    private static async Task<HashSet<Guid>> LockAssignmentsForUseAsync(this HrDbContext db, Guid[] ids, CancellationToken ct) =>
        [.. await db.Database.SqlQuery<Guid>($"""
            SELECT employee_id AS "Value" FROM hr.employee_sites WHERE tenant_id = {db.RequiredTenantId()} AND employee_id = ANY({ids}) AND is_active ORDER BY id FOR SHARE
            """).ToListAsync(ct)];

    private sealed record LockedEmployeeRow(Guid Id, string Status);
}
