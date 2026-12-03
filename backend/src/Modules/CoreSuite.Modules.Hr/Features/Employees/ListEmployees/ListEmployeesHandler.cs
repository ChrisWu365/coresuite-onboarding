using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.ListEmployees;

public sealed class ListEmployeesHandler(HrDbContext db)
{
    /// <summary>All employees, newest first, optionally only those in one lifecycle status.</summary>
    public async Task<IReadOnlyList<EmployeeSummary>> HandleAsync(LifecycleStatus? lifecycleStatus, CancellationToken ct)
    {
        // Ids are version 7 GUIDs (time-ordered), which settles the order of rows created in the same instant.
        var employees = await db.Employees.AsNoTracking()
            .Where(employee => lifecycleStatus == null || employee.LifecycleStatus == lifecycleStatus)
            .OrderByDescending(employee => employee.CreatedAt)
            .ThenByDescending(employee => employee.Id)
            .ToListAsync(ct);

        return [.. employees.Select(EmployeeSummary.From)];
    }
}
