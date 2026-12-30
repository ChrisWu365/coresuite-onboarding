using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees;

/// <summary>Who the employee list shows and in which order, shared by the list and the ids for a selection so they never differ.</summary>
internal static class EmployeeListFilters
{
    /// <summary>A task also needs its own permission (AC-47.10), checked before anything is read.</summary>
    public static bool MayList(this ICurrentMember member, EmployeeTask? task)
    {
        if (task is not { } asked)
        {
            return true;
        }

        // These two need only employees.read, but they are about records a limited member does not see (AC-55.17).
        if (member.SiteLimited && asked is EmployeeTask.RightToWorkMissing or EmployeeTask.LastDayPassed)
        {
            return false;
        }

        return RequiredFor(asked) is not { } permission || member.Has(permission);
    }

    /// <summary>The search and the filters that also narrow the counts of the tabs.</summary>
    public static async Task<IQueryable<Employee>> FilteredAsync(
        this HrDbContext db, EmployeeListFilter filter, IFieldProtector protector, DateOnly today, CancellationToken ct)
    {
        var found = db.Employees.AsNoTracking().Matching(filter.Search, protector);
        var assigned = db.EmployeeSites.Where(EmployeeSite.ActiveOn(today));
        if (filter.SiteId is { } siteId)
        {
            found = found.Where(employee => assigned.Any(row => row.EmployeeId == employee.Id && row.SiteId == siteId));
        }

        if (filter.WithoutSite)
        {
            found = found.Where(employee => !assigned.Any(row => row.EmployeeId == employee.Id));
        }

        if (filter.Task is { } task)
        {
            var ids = await db.TaskIdsAsync(task, today, ct);
            found = found.Where(employee => ids.Contains(employee.Id));
        }

        return found;
    }

    /// <summary>The filters of the tab itself.</summary>
    public static IQueryable<Employee> InTab(this IQueryable<Employee> found, EmployeeListFilter filter)
    {
        if (filter.LifecycleStatus is { } status)
        {
            found = found.Where(employee => employee.LifecycleStatus == status);
        }

        return filter.CurrentOnly ? found.Where(employee => employee.LifecycleStatus != LifecycleStatus.Inactive) : found;
    }

    // The id settles equal values, so a row is on exactly one page. Ids are version 7 GUIDs (time-ordered).
    public static IOrderedQueryable<Employee> InOrder(this IQueryable<Employee> employees, EmployeeSort? sort) => (sort ?? EmployeeSort.Newest) switch
    {
        EmployeeSort.Newest => employees.OrderByDescending(employee => employee.CreatedAt).ThenByDescending(employee => employee.Id),
        EmployeeSort.Name => employees
            .OrderBy(employee => EF.Functions.Collate(employee.FullName, ListSearch.NameCollation)).ThenBy(employee => employee.Id),
        EmployeeSort.StartDate => employees
            .OrderBy(employee => employee.StartDate == null)
            .ThenByDescending(employee => employee.StartDate)
            .ThenByDescending(employee => employee.Id),
        _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
    };

    private static PermissionKey? RequiredFor(EmployeeTask task) => task switch
    {
        EmployeeTask.VisaExpired or EmployeeTask.VisaExpiresSoon => PermissionKey.SensitiveDataRead,
        EmployeeTask.ContractsAwaitingSignature => PermissionKey.ContractsRead,
        EmployeeTask.HsOutstanding or EmployeeTask.HsMissing => PermissionKey.HsRead,
        _ => null,
    };

    private static List<Guid> Ids(List<Employee> employees) => [.. employees.Select(employee => employee.Id)];

    /// <summary>The people of a task, by the same queries the dashboard counts with.</summary>
    private static async Task<List<Guid>> TaskIdsAsync(this HrDbContext db, EmployeeTask task, DateOnly today, CancellationToken ct) => task switch
    {
        EmployeeTask.VisaExpired => Ids(EmployeeTaskQueries.VisaExpired(await EmployeeTaskQueries.WithVisaDateAsync(db, ct), today)),
        EmployeeTask.VisaExpiresSoon => Ids(EmployeeTaskQueries.VisaExpiresSoon(await EmployeeTaskQueries.WithVisaDateAsync(db, ct), today)),
        EmployeeTask.RightToWorkMissing => await EmployeeTaskQueries.RightToWorkMissing(db).Select(employee => employee.Id).ToListAsync(ct),
        EmployeeTask.LastDayPassed => await EmployeeTaskQueries.LastDayPassed(db, today).Select(employee => employee.Id).ToListAsync(ct),
        EmployeeTask.ContractsAwaitingSignature => [.. (await EmployeeTaskQueries.ContractsAwaitingAsync(db, today, ct)).Select(row => row.EmployeeId)],
        EmployeeTask.HsOutstanding => await EmployeeTaskQueries.HsOutstanding(db).Select(row => row.EmployeeId).Distinct().ToListAsync(ct),
        EmployeeTask.HsMissing => await EmployeeTaskQueries.MissingMandatoryHs(db).Select(employee => employee.Id).ToListAsync(ct),
        _ => throw new ArgumentOutOfRangeException(nameof(task), task, null),
    };
}
