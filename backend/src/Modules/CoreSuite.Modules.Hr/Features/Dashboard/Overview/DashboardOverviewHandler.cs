using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Overview;

/// <summary>
/// The dashboard overview. Every part belongs to one area and is read only when the member may read that area: its counts are
/// <c>null</c> otherwise, its rows are left out, and no query runs for it (AC-31.10).
/// </summary>
public sealed class DashboardOverviewHandler(HrDbContext db, ICurrentMember member)
{
    // Invited up to ReadyForActivation: every candidate still on the way in (Rejected and Active are finished).
    private static readonly CandidateStatus[] OnboardingStatuses =
    [
        CandidateStatus.Invited, CandidateStatus.DetailsSubmitted, CandidateStatus.PendingReview,
        CandidateStatus.ContractReady, CandidateStatus.ContractSigned, CandidateStatus.ReadyForActivation,
    ];

    public async Task<DashboardOverviewResponse> HandleAsync(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var today = WorkCalendar.Today(now);
        var canCandidates = member.Has(PermissionKey.CandidatesRead);
        var canEmployees = member.Has(PermissionKey.EmployeesRead);
        var canSites = member.Has(PermissionKey.SitesRead);
        IReadOnlyList<SiteAllocationItem> sites = canSites ? await SitesAsync(today, ct) : [];
        IReadOnlyList<UnassignedPerson> unassigned = canEmployees ? await UnassignedAsync(today, ct) : [];
        var starts = canCandidates ? await OnboardingStartsAsync(ct) : null;
        var leaving = canEmployees ? await LeavingAsync(ct) : null;
        return new DashboardOverviewResponse(
            new WorkforceSummary(
                Active: canEmployees ? await db.Employees.CountAsync(employee => employee.LifecycleStatus == LifecycleStatus.Active, ct) : null,
                ActiveSites: canSites ? sites.Count(site => site.Headcount > 0) : null,
                Onboarding: starts?.Count,
                OnboardingFirstStart: starts?.Min(),
                OnboardingLastStart: starts?.Max(),
                Offboarding: leaving?.Count,
                NextOffboardingName: leaving?.FirstOrDefault()?.FullName,
                NextOffboardingDate: leaving?.FirstOrDefault()?.OffboardingDate,
                NotAssigned: canEmployees ? unassigned.Count : null),
            canCandidates ? await new OnboardingTasks(db).LoadAsync(now, ct) : [],
            await new ComplianceTasks(db, member).LoadAsync(today, ct),
            sites,
            unassigned);
    }

    private async Task<IReadOnlyList<SiteAllocationItem>> SitesAsync(DateOnly today, CancellationToken ct)
    {
        // Counted from the current assignments of Active employees only; an inactive site is not listed.
        var counts = await db.EmployeeSites.AsNoTracking()
            .Where(EmployeeSite.ActiveOn(today))
            .Join(db.Employees.Where(employee => employee.LifecycleStatus == LifecycleStatus.Active),
                assignment => assignment.EmployeeId, employee => employee.Id, (assignment, _) => assignment.SiteId)
            .GroupBy(siteId => siteId)
            .Select(group => new { SiteId = group.Key, Headcount = group.Count() })
            .ToDictionaryAsync(row => row.SiteId, row => row.Headcount, ct);
        return (await db.Sites.AsNoTracking().Where(site => site.IsActive).Select(site => new { site.Id, site.Name }).ToListAsync(ct))
            .Select(site => new SiteAllocationItem(site.Id, site.Name, counts.GetValueOrDefault(site.Id)))
            .OrderByDescending(site => site.Headcount).ThenBy(site => site.SiteName, StringComparer.OrdinalIgnoreCase).ThenBy(site => site.SiteId)
            .ToList();
    }

    private async Task<IReadOnlyList<UnassignedPerson>> UnassignedAsync(DateOnly today, CancellationToken ct) =>
        (await db.Employees.AsNoTracking()
            .Where(employee => employee.LifecycleStatus == LifecycleStatus.Active
                && !db.EmployeeSites.Where(EmployeeSite.ActiveOn(today)).Any(assignment => assignment.EmployeeId == employee.Id))
            .Select(employee => new UnassignedPerson(employee.Id, employee.FullName))
            .ToListAsync(ct))
        .OrderBy(person => person.FullName, StringComparer.OrdinalIgnoreCase).ThenBy(person => person.Id)
        .ToList();

    private async Task<List<DateOnly?>> OnboardingStartsAsync(CancellationToken ct) =>
        await db.Candidates.AsNoTracking().Where(candidate => OnboardingStatuses.Contains(candidate.Status))
            .Select(candidate => candidate.StartDate).ToListAsync(ct);

    private async Task<List<LeavingEmployee>> LeavingAsync(CancellationToken ct) =>
        await db.Employees.AsNoTracking()
            .Where(employee => employee.LifecycleStatus == LifecycleStatus.OffboardingInProgress)
            .OrderBy(employee => employee.OffboardingDate).ThenBy(employee => employee.Id)
            .Select(employee => new LeavingEmployee(employee.FullName, employee.OffboardingDate))
            .ToListAsync(ct);
}

internal sealed record LeavingEmployee(string FullName, DateOnly? OffboardingDate);
