using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.GetEmployee;

public sealed class GetEmployeeHandler(HrDbContext db, ICurrentMember member)
{
    /// <summary>The employee with its profile, its documents and its history, oldest entry first.</summary>
    public async Task<Result<EmployeeDetail>> HandleAsync(Guid id, CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (employee is null)
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound);
        }

        var detail = await db.BuildDetailAsync(employee, DetailAccess.Of(member), ct);
        // The last assignment at the member's sites ended between the two reads: unknown, as on the next request (AC-55.28).
        return member.SiteLimited && detail.Assignments.Count == 0
            ? Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound)
            : Result.Success(detail);
    }
}
