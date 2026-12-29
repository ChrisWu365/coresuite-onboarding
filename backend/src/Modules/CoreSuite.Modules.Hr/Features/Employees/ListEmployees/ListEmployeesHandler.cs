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
        if (!member.MayList(query.Task))
        {
            return Result.Failure<EmployeePage>(PermissionErrors.PermissionDenied);
        }

        if (ListSearch.Refusal(query.Page, query.Search) is { } refusal)
        {
            return Result.Failure<EmployeePage>(refusal);
        }

        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var found = await db.FilteredAsync(query, protector, today, ct);
        var counts = await CountAsync(found, ct);

        var listed = found.InTab(query);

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

        var employees = await listed.InOrder(query.Sort)
            .Skip(ListSearch.SkippedBy(query.Page)).Take(ListSearch.PageSize)
            .ToListAsync(ct);
        var activeSites = await db.ListActiveSitesAsync([.. employees.Select(employee => employee.Id)], today, ct);
        return Result.Success(new EmployeePage(
            [.. employees.Select(employee => EmployeeSummary.From(employee, [.. activeSites[employee.Id]]))],
            total, query.Page, ListSearch.PageSize, counts));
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
}
