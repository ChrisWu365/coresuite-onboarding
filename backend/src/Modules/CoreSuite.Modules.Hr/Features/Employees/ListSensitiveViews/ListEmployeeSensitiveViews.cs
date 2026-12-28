using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.ListSensitiveViews;

/// <summary>
/// The log of an employee record, with the entries of the candidate record the employee came from (AC-41.16): it holds the same
/// person's details. Unknown employee: 404.
/// </summary>
public sealed class ListEmployeeSensitiveViewsHandler(HrDbContext db)
{
    public async Task<Result<SensitiveViewPage>> HandleAsync(Guid id, Guid? before, CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().Where(row => row.Id == id).Select(row => new { row.CandidateId }).SingleOrDefaultAsync(ct);
        if (employee is null)
        {
            return Result.Failure<SensitiveViewPage>(EmployeeErrors.NotFound);
        }

        // An imported employee has no candidate. Comparing with a null id would become IS NULL in SQL and list the entries of
        // every other employee (AC-54.29), so the candidate condition is added only when there is one.
        var views = db.SensitiveViews.AsNoTracking();
        views = employee.CandidateId is { } candidateId
            ? views.Where(view => view.EmployeeId == id || view.CandidateId == candidateId)
            : views.Where(view => view.EmployeeId == id);

        return Result.Success(await views.ReadPageAsync(before, true, ct));
    }
}
