using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Sites.ListSiteAssignments;

public sealed record SiteAssignmentResponse(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string PositionTitle,
    string RoleAtSite,
    DateOnly StartDate,
    DateOnly? EndDate,
    bool IsActive);

public sealed class ListSiteAssignmentsHandler(HrDbContext db)
{
    /// <summary>The assignments at a site: active first, then ended, each newest start first.</summary>
    public async Task<Result<IReadOnlyList<SiteAssignmentResponse>>> HandleAsync(Guid siteId, CancellationToken ct)
    {
        if (!await db.Sites.AnyAsync(site => site.Id == siteId, ct))
        {
            return Result.Failure<IReadOnlyList<SiteAssignmentResponse>>(SiteErrors.NotFound);
        }

        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var rows = await db.EmployeeSites.AsNoTracking()
            .Where(row => row.SiteId == siteId)
            .OrderByDescending(EmployeeSite.ActiveOn(today))
            .ThenByDescending(row => row.StartDate)
            .ThenByDescending(row => row.Id)
            .ToListAsync(ct);

        // Name and position are encrypted columns: load the employees as entities so they are decrypted on read.
        var employeeIds = rows.Select(row => row.EmployeeId).Distinct().ToList();
        var employees = await db.Employees.AsNoTracking()
            .Where(employee => employeeIds.Contains(employee.Id))
            .ToDictionaryAsync(employee => employee.Id, ct);

        return Result.Success<IReadOnlyList<SiteAssignmentResponse>>([.. rows.Select(row => new SiteAssignmentResponse(
            row.Id,
            row.EmployeeId,
            employees[row.EmployeeId].FullName,
            employees[row.EmployeeId].PositionTitle,
            row.RoleAtSite,
            row.StartDate,
            row.EndDate,
            row.IsActiveOn(today)))]);
    }
}
