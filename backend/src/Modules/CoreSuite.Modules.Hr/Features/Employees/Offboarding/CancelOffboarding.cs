using System.Globalization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Employees.Offboarding;

public sealed class CancelOffboardingHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member)
{
    /// <summary>Back to the earlier status. Site assignments and contracts are not touched: starting changed none of them.</summary>
    public async Task<Result<EmployeeDetail>> HandleAsync(Guid employeeId, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // The employee row lock: a completion at the same moment runs before or after, and the second sees its status.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmployeeByIdAsync(employeeId, ct) is not { } employee)
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound);
        }

        var from = employee.LifecycleStatus;
        DateOnly planned;
        try
        {
            planned = employee.CancelOffboarding();
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeDetail>(exception.Error);
        }

        db.AddEmployeeTransition(
            employee, EmployeeAuditActions.OffboardingCancelled, from, actor, DateTimeOffset.UtcNow,
            planned.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.BuildDetailAsync(employee, DetailAccess.Of(member), ct));
    }
}
