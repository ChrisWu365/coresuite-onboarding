using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Overview;

/// <summary>The tasks about the right to work; who may see each is decided by <see cref="ComplianceTasks"/>.</summary>
internal static class RightToWorkTasks
{
    public static DashboardTask? VisaExpired(IEnumerable<Employee> visas, DateOnly today) =>
        Visa(DashboardTaskKind.VisaExpired, overdue: true, EmployeeTaskQueries.VisaExpired(visas, today));

    public static DashboardTask? VisaExpiresSoon(IEnumerable<Employee> visas, DateOnly today) =>
        Visa(DashboardTaskKind.VisaExpiresSoon, overdue: false, EmployeeTaskQueries.VisaExpiresSoon(visas, today));

    // No expiry date (AC-41.7): the task names the person, and the date is a full value that leaves the server only through the log.
    private static DashboardTask? Visa(DashboardTaskKind kind, bool overdue, List<Employee> employees) =>
        TaskRows.Build(kind, overdue, [.. employees.Select(employee => new TaskSubject(employee.Id, employee.FullName, null))]);

    public static async Task<DashboardTask?> MissingAsync(HrDbContext db, CancellationToken ct)
    {
        var missing = EmployeeTaskQueries.RightToWorkMissing(db);
        var count = await missing.CountAsync(ct);
        if (count == 0)
        {
            return null;
        }

        var oldest = await missing.OrderBy(employee => employee.CreatedAt).ThenBy(employee => employee.Id)
            .Take(TaskRows.MaxNames)
            .Select(employee => new { employee.Id, employee.FullName, employee.CreatedAt })
            .ToListAsync(ct);
        return TaskRows.Build(
            DashboardTaskKind.RightToWorkMissing, overdue: false,
            [.. oldest.Select(row => new TaskSubject(row.Id, row.FullName, row.CreatedAt))], total: count);
    }
}
