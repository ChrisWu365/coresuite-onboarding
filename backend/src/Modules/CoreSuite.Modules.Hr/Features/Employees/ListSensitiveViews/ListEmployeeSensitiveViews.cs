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
        var candidateId = await db.Employees.AsNoTracking().Where(row => row.Id == id).Select(row => (Guid?)row.CandidateId).SingleOrDefaultAsync(ct);
        if (candidateId is null)
        {
            return Result.Failure<SensitiveViewPage>(EmployeeErrors.NotFound);
        }

        return Result.Success(await db.SensitiveViews.AsNoTracking()
            .Where(view => view.EmployeeId == id || view.CandidateId == candidateId).ReadPageAsync(before, true, ct));
    }
}
