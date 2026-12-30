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
        // Assignment and person in one query: somebody who leaves the member's view in between is simply not in it (AC-55.28).
        // Name and position are encrypted columns, so the person is loaded as an entity and decrypted on read.
        var found = await db.EmployeeSites.AsNoTracking()
            .Where(row => row.SiteId == siteId)
            .Join(db.Employees.AsNoTracking(), row => row.EmployeeId, employee => employee.Id, (row, employee) => new { row, employee })
            .ToListAsync(ct);
        var rows = found
            .OrderByDescending(pair => pair.row.IsActiveOn(today))
            .ThenByDescending(pair => pair.row.StartDate)
            .ThenByDescending(pair => pair.row.Id);

        return Result.Success<IReadOnlyList<SiteAssignmentResponse>>([.. rows.Select(pair => new SiteAssignmentResponse(
            pair.row.Id,
            pair.row.EmployeeId,
            pair.employee.FullName,
            pair.employee.PositionTitle,
            pair.row.RoleAtSite,
            pair.row.StartDate,
            pair.row.EndDate,
            pair.row.IsActiveOn(today)))]);
    }
}
