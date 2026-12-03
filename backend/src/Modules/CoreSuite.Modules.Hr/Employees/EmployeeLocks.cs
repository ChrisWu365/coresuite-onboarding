using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// Loads an employee for a change and locks its row (<c>SELECT … FOR UPDATE</c>) until the caller's transaction
/// ends, so two changes to the same employee run one after the other instead of overwriting each other
/// unnoticed. The row has no concurrency token; call inside a transaction.
/// </summary>
internal static class EmployeeLocks
{
    public static async Task<Employee?> LockEmployeeByIdAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        // Materialized before SingleOrDefault so the statement runs as written: composing over it would wrap it in a subquery.
        (await db.Employees.FromSql($"SELECT * FROM hr.employees WHERE id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
}
