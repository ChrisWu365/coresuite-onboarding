using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.ListEmployees;

public sealed class ListEmployeesHandler(HrDbContext db, ICurrentMember member)
{
    /// <summary>
    /// All employees, newest first, optionally only those in one lifecycle status and / or with an active
    /// assignment at one site (an unknown site simply has none) and / or among the people of one dashboard task. A task also
    /// needs its own permission (AC-47.10), checked before anything is read.
    /// </summary>
    public async Task<Result<IReadOnlyList<EmployeeSummary>>> HandleAsync(
        LifecycleStatus? lifecycleStatus, Guid? siteId, EmployeeTask? task, CancellationToken ct)
    {
        if (task is { } asked && RequiredFor(asked) is { } permission && !member.Has(permission))
        {
            return Result.Failure<IReadOnlyList<EmployeeSummary>>(PermissionErrors.PermissionDenied);
        }

        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var taskIds = task is { } filter ? await TaskIdsAsync(filter, today, ct) : null;
        // Ids are version 7 GUIDs (time-ordered), which settles the order of rows created in the same instant.
        var employees = await db.Employees.AsNoTracking()
            .Where(employee => lifecycleStatus == null || employee.LifecycleStatus == lifecycleStatus)
            .Where(employee => siteId == null
                || db.EmployeeSites.Where(EmployeeSite.ActiveOn(today)).Any(row => row.EmployeeId == employee.Id && row.SiteId == siteId))
            .Where(employee => taskIds == null || taskIds.Contains(employee.Id))
            .OrderByDescending(employee => employee.CreatedAt)
            .ThenByDescending(employee => employee.Id)
            .ToListAsync(ct);

        var activeSites = await db.ListActiveSitesAsync([.. employees.Select(employee => employee.Id)], today, ct);
        return Result.Success<IReadOnlyList<EmployeeSummary>>(
            [.. employees.Select(employee => EmployeeSummary.From(employee, [.. activeSites[employee.Id]]))]);
    }

    private static PermissionKey? RequiredFor(EmployeeTask task) => task switch
    {
        EmployeeTask.VisaExpired => PermissionKey.SensitiveDataRead,
        EmployeeTask.ContractsAwaitingSignature => PermissionKey.ContractsRead,
        EmployeeTask.HsOutstanding => PermissionKey.HsRead,
        _ => null,
    };

    /// <summary>The people of a task, by the same queries the dashboard counts with.</summary>
    private async Task<List<Guid>> TaskIdsAsync(EmployeeTask task, DateOnly today, CancellationToken ct) => task switch
    {
        EmployeeTask.VisaExpired => [.. (await EmployeeTaskQueries.VisaExpiredAsync(db, today, ct)).Select(employee => employee.Id)],
        EmployeeTask.LastDayPassed => await EmployeeTaskQueries.LastDayPassed(db, today).Select(employee => employee.Id).ToListAsync(ct),
        EmployeeTask.ContractsAwaitingSignature => [.. (await EmployeeTaskQueries.ContractsAwaitingAsync(db, today, ct)).Select(row => row.EmployeeId)],
        EmployeeTask.HsOutstanding => await EmployeeTaskQueries.HsOutstanding(db).Select(row => row.EmployeeId).Distinct().ToListAsync(ct),
        _ => throw new ArgumentOutOfRangeException(nameof(task), task, null),
    };
}
