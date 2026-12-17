using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.GetEmployee;

public sealed class GetEmployeeHandler(HrDbContext db, ICurrentMember member)
{
    /// <summary>The employee with its profile, its documents and its history, oldest entry first.</summary>
    public async Task<Result<EmployeeDetail>> HandleAsync(Guid id, CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        return employee is null
            ? Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound)
            : Result.Success(await db.BuildDetailAsync(employee, DetailAccess.Of(member), ct));
    }
}
