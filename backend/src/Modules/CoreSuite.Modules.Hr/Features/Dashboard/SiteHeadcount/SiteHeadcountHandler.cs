using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Dashboard.SiteHeadcount;

public sealed class SiteHeadcountHandler(HrDbContext db)
{
    public async Task<IReadOnlyList<SiteHeadcountItem>> HandleAsync(CancellationToken ct) =>
        // By name (ids settle equal names from different casing). Sites without staff stay in the list with 0.
        await db.Sites.AsNoTracking()
            .Where(site => site.IsActive)
            .OrderBy(site => site.Name)
            .ThenBy(site => site.Id)
            .Select(site => new SiteHeadcountItem(
                site.Id,
                site.Name,
                db.EmployeeSites.Count(assignment => assignment.SiteId == site.Id
                    && assignment.IsActive
                    && db.Employees.Any(employee => employee.Id == assignment.EmployeeId
                        && employee.LifecycleStatus == LifecycleStatus.Active))))
            .ToListAsync(ct);
}
