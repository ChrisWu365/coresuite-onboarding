using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.Overview;

public sealed class DashboardOverviewHandler(HrDbContext db)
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
        var (sites, unassigned) = await SitesAsync(today, ct);
        return new DashboardOverviewResponse(
            await WorkforceAsync(sites, unassigned, ct),
            await new OnboardingTasks(db).LoadAsync(now, ct),
            await new ComplianceTasks(db).LoadAsync(today, ct),
            sites,
            unassigned);
    }

    private async Task<(IReadOnlyList<SiteAllocationItem> Sites, IReadOnlyList<UnassignedPerson> Unassigned)> SitesAsync(DateOnly today, CancellationToken ct)
    {
        // Counted from the current assignments of Active employees only; an inactive site is not listed.
        var counts = await db.EmployeeSites.AsNoTracking()
            .Where(EmployeeSite.ActiveOn(today))
            .Join(db.Employees.Where(employee => employee.LifecycleStatus == LifecycleStatus.Active),
                assignment => assignment.EmployeeId, employee => employee.Id, (assignment, _) => assignment.SiteId)
            .GroupBy(siteId => siteId)
            .Select(group => new { SiteId = group.Key, Headcount = group.Count() })
            .ToDictionaryAsync(row => row.SiteId, row => row.Headcount, ct);
        var sites = (await db.Sites.AsNoTracking().Where(site => site.IsActive).Select(site => new { site.Id, site.Name }).ToListAsync(ct))
            .Select(site => new SiteAllocationItem(site.Id, site.Name, counts.GetValueOrDefault(site.Id)))
            .OrderByDescending(site => site.Headcount).ThenBy(site => site.SiteName, StringComparer.OrdinalIgnoreCase).ThenBy(site => site.SiteId)
            .ToList();
        var unassigned = (await db.Employees.AsNoTracking()
                .Where(employee => employee.LifecycleStatus == LifecycleStatus.Active
                    && !db.EmployeeSites.Where(EmployeeSite.ActiveOn(today)).Any(assignment => assignment.EmployeeId == employee.Id))
                .Select(employee => new UnassignedPerson(employee.Id, employee.FullName))
                .ToListAsync(ct))
            .OrderBy(person => person.FullName, StringComparer.OrdinalIgnoreCase).ThenBy(person => person.Id)
            .ToList();
        return (sites, unassigned);
    }

    private async Task<WorkforceSummary> WorkforceAsync(IReadOnlyList<SiteAllocationItem> sites, IReadOnlyList<UnassignedPerson> unassigned, CancellationToken ct)
    {
        var active = await db.Employees.CountAsync(employee => employee.LifecycleStatus == LifecycleStatus.Active, ct);
        var starts = await db.Candidates.AsNoTracking().Where(candidate => OnboardingStatuses.Contains(candidate.Status))
            .Select(candidate => candidate.StartDate).ToListAsync(ct);
        var leaving = await db.Employees.AsNoTracking()
            .Where(employee => employee.LifecycleStatus == LifecycleStatus.OffboardingInProgress)
            .OrderBy(employee => employee.OffboardingDate).ThenBy(employee => employee.Id)
            .Select(employee => new { employee.FullName, employee.OffboardingDate })
            .ToListAsync(ct);
        return new WorkforceSummary(
            active,
            sites.Count(site => site.Headcount > 0),
            starts.Count,
            starts.Min(),
            starts.Max(),
            leaving.Count,
            leaving.FirstOrDefault()?.FullName,
            leaving.FirstOrDefault()?.OffboardingDate,
            unassigned.Count);
    }
}
