using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.EndAssignment;

// Required in the payload: a missing date must be rejected, not read as the default date.
public sealed record EndAssignmentRequest([property: JsonRequired] DateOnly EndDate);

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
        // Locked: a site deactivation may be ending this very assignment; waiting for it turns this into "already ended".
        var assignment = await db.LockAssignmentAsync(assignmentId, employeeId, ct);
        if (assignment is null)
        {
            return Result.Failure<EmployeeSiteResponse>(EmployeeSiteErrors.AssignmentNotFound);
        }

        // The New Zealand calendar day, which is ahead of UTC for most of the day.
        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);

        // A scheduled end that has passed means the assignment is already over: the close is saved now (committed even
        // though the request is refused, as a rollback would discard it) and no audit row is written (AC-26.11, AC-27.1).
        if (assignment.CloseIfLapsed(today))
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(CancellationToken.None);
            return Result.Failure<EmployeeSiteResponse>(EmployeeSite.AlreadyEnded);
        }

        try
        {
            assignment.End(request.EndDate, today);
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeSiteResponse>(exception.Error);
        }

        var siteName = await db.Sites.Where(site => site.Id == assignment.SiteId).Select(site => site.Name).SingleAsync(ct);
        db.AddEmployeeAction(employee, EmployeeAuditActions.SiteAssignmentEnded, actor, DateTimeOffset.UtcNow, siteName);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(EmployeeSiteResponse.From(assignment, siteName, today));
    }
}
