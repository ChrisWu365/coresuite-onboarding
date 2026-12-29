using CoreSuite.Modules.Hr.Features.Employees.ListEmployees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.ListEmployeeIds;

/// <summary>Everyone a filter of the employee list matches, as ids that a bulk action can be given.</summary>
/// <param name="Ids">The first 500 matches, in the order of the list.</param>
/// <param name="TotalCount">Employees that match, also beyond the first 500.</param>
public sealed record EmployeeSelection(Guid[] Ids, int TotalCount);

public sealed class ListEmployeeIdsHandler(HrDbContext db, ICurrentMember member, IFieldProtector protector)
{
    /// <summary>The same people as the list, in its order; only ids are read, so nothing is decrypted.</summary>
    public async Task<Result<EmployeeSelection>> HandleAsync(EmployeeListFilter filter, CancellationToken ct)
    {
        if (!member.MayList(filter.Task))
        {
            return Result.Failure<EmployeeSelection>(PermissionErrors.PermissionDenied);
        }

        if (ListSearch.Refusal(1, filter.Search) is { } refusal)
        {
            return Result.Failure<EmployeeSelection>(refusal);
        }

        var found = await db.FilteredAsync(filter, protector, WorkCalendar.Today(DateTimeOffset.UtcNow), ct);
        var listed = found.InTab(filter);
        var total = await listed.CountAsync(ct);
        var ids = await listed.InOrder(filter.Sort).Take(BulkLimits.MaxPeople).Select(employee => employee.Id).ToArrayAsync(ct);
        return Result.Success(new EmployeeSelection(ids, total));
    }
}
