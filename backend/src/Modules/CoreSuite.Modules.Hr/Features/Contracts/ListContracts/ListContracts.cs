using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Contracts.ListContracts;

public sealed class ListContractsHandler(HrDbContext db)
{
    /// <summary>The contracts of an employee, newest first; an employee without any gets an empty list.</summary>
    public async Task<Result<IReadOnlyList<ContractResponse>>> HandleAsync(Guid employeeId, CancellationToken ct)
    {
        if (!await db.Employees.AnyAsync(employee => employee.Id == employeeId, ct))
        {
            return Result.Failure<IReadOnlyList<ContractResponse>>(EmployeeErrors.NotFound);
        }

        return Result.Success(await db.ListContractsAsync(employeeId, DateTimeOffset.UtcNow, ct));
    }
}
