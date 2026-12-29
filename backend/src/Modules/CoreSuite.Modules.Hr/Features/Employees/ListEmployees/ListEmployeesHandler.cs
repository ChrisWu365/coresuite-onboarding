using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.ListEmployees;

public sealed class ListEmployeesHandler(HrDbContext db, ICurrentMember member, IFieldProtector protector)
{
    /// <summary>
    /// One page of the employees that match every filter and the search. The counts of the tabs follow the search, the site
    /// filters and the task only. A task also needs its own permission (AC-47.10), checked before anything is read. Only the
    /// rows of the page are read as entities, so only their fields are decrypted.
    /// </summary>
    public async Task<Result<EmployeePage>> HandleAsync(EmployeeListQuery query, CancellationToken ct)
    {
        if (query.Task is { } asked && RequiredFor(asked) is { } permission && !member.Has(permission))
        {
            return Result.Failure<EmployeePage>(PermissionErrors.PermissionDenied);
        }

        if (ListSearch.Refusal(query.Page, query.Search) is { } refusal)
        {
            return Result.Failure<EmployeePage>(refusal);
        }

        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var found = await FilteredAsync(query, today, ct);
        var counts = await CountAsync(found, ct);

        var listed = found;
        if (query.LifecycleStatus is { } status)
        {
            listed = listed.Where(employee => employee.LifecycleStatus == status);
        }

        if (query.CurrentOnly)
        {
            listed = listed.Where(employee => employee.LifecycleStatus != LifecycleStatus.Inactive);
        }

        // Taken from the counts shown beside the tabs where one tab is asked for, so the two never disagree.
        var total = (query.LifecycleStatus, query.CurrentOnly) switch
        {
            (null, false) => counts.Current + counts.Inactive,
            (null, true) => counts.Current,
            (LifecycleStatus.OnboardingInProgress, false) => counts.OnboardingInProgress,
            (LifecycleStatus.Active, false) => counts.Active,
            (LifecycleStatus.OffboardingInProgress, false) => counts.OffboardingInProgress,
            (LifecycleStatus.Inactive, false) => counts.Inactive,
            _ => await listed.CountAsync(ct),
        };

        var employees = await Ordered(listed, query.Sort ?? EmployeeSort.Newest)
            .Skip(ListSearch.SkippedBy(query.Page)).Take(ListSearch.PageSize)
            .ToListAsync(ct);
        var activeSites = await db.ListActiveSitesAsync([.. employees.Select(employee => employee.Id)], today, ct);
        return Result.Success(new EmployeePage(
            [.. employees.Select(employee => EmployeeSummary.From(employee, [.. activeSites[employee.Id]]))],
            total, query.Page, ListSearch.PageSize, counts));
    }

    /// <summary>The search and the filters that also narrow the counts of the tabs.</summary>
    private async Task<IQueryable<Employee>> FilteredAsync(EmployeeListQuery query, DateOnly today, CancellationToken ct)
    {
        var found = db.Employees.AsNoTracking().Matching(query.Search, protector);
        var assigned = db.EmployeeSites.Where(EmployeeSite.ActiveOn(today));
        if (query.SiteId is { } siteId)
        {
            found = found.Where(employee => assigned.Any(row => row.EmployeeId == employee.Id && row.SiteId == siteId));
        }

        if (query.WithoutSite)
        {
            found = found.Where(employee => !assigned.Any(row => row.EmployeeId == employee.Id));
        }

        if (query.Task is { } task)
        {
            var ids = await TaskIdsAsync(task, today, ct);
            found = found.Where(employee => ids.Contains(employee.Id));
        }

        return found;
    }

    private static async Task<EmployeeCounts> CountAsync(IQueryable<Employee> found, CancellationToken ct)
    {
        var byStatus = await found
            .GroupBy(employee => employee.LifecycleStatus)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Status, row => row.Count, ct);
        var onboarding = byStatus.GetValueOrDefault(LifecycleStatus.OnboardingInProgress);
        var active = byStatus.GetValueOrDefault(LifecycleStatus.Active);
        var offboarding = byStatus.GetValueOrDefault(LifecycleStatus.OffboardingInProgress);
        return new EmployeeCounts(
            onboarding + active + offboarding, onboarding, active, offboarding, byStatus.GetValueOrDefault(LifecycleStatus.Inactive));
    }

    // The id settles equal values, so a row is on exactly one page. Ids are version 7 GUIDs (time-ordered).
    private static IOrderedQueryable<Employee> Ordered(IQueryable<Employee> employees, EmployeeSort sort) => sort switch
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
    private async Task<List<Guid>> TaskIdsAsync(EmployeeTask task, DateOnly today, CancellationToken ct) => task switch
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
