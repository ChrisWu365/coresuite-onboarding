using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.EndAssignment;

public sealed record EndAssignmentRequest(DateOnly EndDate);

public sealed class EndAssignmentValidator : AbstractValidator<EndAssignmentRequest>
{
    public EndAssignmentValidator() =>
        // A missing date binds to the default value.
        RuleFor(request => request.EndDate).NotEqual(default(DateOnly)).WithMessage("End date is required.");
}

public sealed class EndAssignmentHandler(HrDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<EmployeeSiteResponse>> HandleAsync(
        Guid employeeId, Guid assignmentId, EndAssignmentRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmployeeByIdAsync(employeeId, ct) is not { } employee)
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeErrors.NotFound);
        }

        // Looked up by employee as well: another employee's assignment is not found, not ended.
        var assignment = await db.EmployeeSites.SingleOrDefaultAsync(row => row.Id == assignmentId && row.EmployeeId == employeeId, ct);
        if (assignment is null)
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeSiteErrors.AssignmentNotFound);
        }

        try
        {
            assignment.End(request.EndDate);
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeSiteResponse>(exception.Message);
        }

        var siteName = await db.Sites.Where(site => site.Id == assignment.SiteId).Select(site => site.Name).SingleAsync(ct);
        db.AddEmployeeAction(employee, EmployeeAuditActions.SiteAssignmentEnded, actor, DateTimeOffset.UtcNow, siteName);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(EmployeeSiteResponse.From(assignment, siteName));
    }
}
