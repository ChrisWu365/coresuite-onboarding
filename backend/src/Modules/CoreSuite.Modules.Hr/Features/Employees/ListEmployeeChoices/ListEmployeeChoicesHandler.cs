using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.ListEmployeeChoices;

public sealed class ListEmployeeChoicesHandler(HrDbContext db)
{
    /// <summary>Every employee who has not left, by name. Projected in SQL, so no encrypted field is read.</summary>
    public async Task<IReadOnlyList<EmployeeChoice>> HandleAsync(CancellationToken ct) =>
        await db.Employees.AsNoTracking()
            .Where(employee => employee.LifecycleStatus != LifecycleStatus.Inactive)
            .OrderBy(employee => EF.Functions.Collate(employee.FullName, ListSearch.NameCollation))
            .ThenBy(employee => employee.Id)
            .Select(employee => new EmployeeChoice(employee.Id, employee.FullName, employee.PositionTitle, employee.LifecycleStatus))
            .ToListAsync(ct);
}
