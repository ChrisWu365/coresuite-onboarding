using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees;

internal static class EmployeeSiteQueries
{
    /// <summary>
    /// The assignments of one employee: active first, then ended, each newest start first (ids are time-ordered
    /// version 7 GUIDs, which settles equal start dates).
    /// </summary>
    public static async Task<IReadOnlyList<EmployeeSiteResponse>> ListAssignmentsOfAsync(
        this HrDbContext db, Guid employeeId, CancellationToken ct)
    {
        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var rows = await db.EmployeeSites.AsNoTracking()
            .Where(row => row.EmployeeId == employeeId)
            .OrderByDescending(EmployeeSite.ActiveOn(today))
            .ThenByDescending(row => row.StartDate)
            .ThenByDescending(row => row.Id)
            .ToListAsync(ct);

        var siteIds = rows.Select(row => row.SiteId).Distinct().ToList();
        var names = await db.Sites.AsNoTracking()
            .Where(site => siteIds.Contains(site.Id))
            .ToDictionaryAsync(site => site.Id, site => site.Name, ct);

        return [.. rows.Select(row => EmployeeSiteResponse.From(row, names[row.SiteId], today))];
    }

    /// <summary>The active sites of several employees in one query, so a list does not query once per employee.</summary>
    public static async Task<ILookup<Guid, ActiveSiteResponse>> ListActiveSitesAsync(
        this HrDbContext db, IReadOnlyCollection<Guid> employeeIds, DateOnly today, CancellationToken ct)
    {
        var rows = await db.EmployeeSites.AsNoTracking()
            .Where(EmployeeSite.ActiveOn(today))
            .Where(row => employeeIds.Contains(row.EmployeeId))
            .Join(db.Sites, row => row.SiteId, site => site.Id, (row, site) => new { row.EmployeeId, SiteId = site.Id, site.Name })
            .OrderBy(row => row.Name)
            .ThenBy(row => row.SiteId)
            .ToListAsync(ct);

        return rows.ToLookup(row => row.EmployeeId, row => new ActiveSiteResponse(row.SiteId, row.Name));
    }
}
