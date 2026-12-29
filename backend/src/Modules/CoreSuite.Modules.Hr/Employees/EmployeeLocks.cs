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
    /// </summary>
    public static async Task<List<LockedEmployee>> LockEmployeesForUseAsync(
        this HrDbContext db, Guid[] ids, CancellationToken ct)
    {
        var rows = await db.Database.SqlQuery<LockedEmployeeRow>($"""
            SELECT id AS "Id", lifecycle_status AS "Status" FROM hr.employees WHERE tenant_id = {db.RequiredTenantId()} AND id = ANY({ids}) ORDER BY id FOR SHARE
            """).ToListAsync(ct);
        return [.. rows.Select(row => new LockedEmployee(row.Id, Enum.Parse<LifecycleStatus>(row.Status)))];
    }

    private sealed record LockedEmployeeRow(Guid Id, string Status);
}
