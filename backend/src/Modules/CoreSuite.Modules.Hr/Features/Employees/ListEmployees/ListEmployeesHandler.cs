using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.ListEmployees;

public sealed class ListEmployeesHandler(HrDbContext db)
{
    /// <summary>
    /// All employees, newest first, optionally only those in one lifecycle status and / or with an active
    /// assignment at one site (an unknown site simply has none).
    /// </summary>
    public async Task<IReadOnlyList<EmployeeSummary>> HandleAsync(
        LifecycleStatus? lifecycleStatus, Guid? siteId, CancellationToken ct)
    {
        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        // Ids are version 7 GUIDs (time-ordered), which settles the order of rows created in the same instant.
        var employees = await db.Employees.AsNoTracking()
            .Where(employee => lifecycleStatus == null || employee.LifecycleStatus == lifecycleStatus)
            .Where(employee => siteId == null
                || db.EmployeeSites.Where(EmployeeSite.ActiveOn(today)).Any(row => row.EmployeeId == employee.Id && row.SiteId == siteId))
            .OrderByDescending(employee => employee.CreatedAt)
            .ThenByDescending(employee => employee.Id)
            .ToListAsync(ct);

        var activeSites = await db.ListActiveSitesAsync([.. employees.Select(employee => employee.Id)], today, ct);
        return [.. employees.Select(employee => EmployeeSummary.From(employee, [.. activeSites[employee.Id]]))];
    }
}
