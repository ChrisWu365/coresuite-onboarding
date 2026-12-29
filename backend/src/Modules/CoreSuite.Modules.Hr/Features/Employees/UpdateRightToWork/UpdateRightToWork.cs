using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Employees.UpdateRightToWork;

/// <summary>
/// The right to work as it should be recorded. <c>WorkRightsStatus</c> is required. <c>VisaExpiryDate</c> is required for
/// <c>WorkVisa</c> and <c>StudentVisa</c> and must be <c>null</c> for the other statuses. <c>Version</c> is required: the
/// <c>version</c> of the employee detail the change was made from.
/// </summary>
public sealed record UpdateRightToWorkRequest(
    WorkRightsStatus? WorkRightsStatus, DateOnly? VisaExpiryDate, [property: JsonRequired] uint Version);

// Only what the request alone can tell. The 10-year range belongs to the domain: it applies to a changed pair only.
public sealed class UpdateRightToWorkValidator : AbstractValidator<UpdateRightToWorkRequest>
{
    public UpdateRightToWorkValidator() => this.AddChecks(request => [
        request.WorkRightsStatus is { } status
            ? WorkRights.CheckPair(status, request.VisaExpiryDate)
            : OnboardingErrors.Invalid("workRightsStatus", "Right to work status is required."),
    ]);
}

public sealed class UpdateRightToWorkHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member)
{
    public async Task<Result<EmployeeDetail>> HandleAsync(Guid id, UpdateRightToWorkRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var employee = await db.LockEmployeeByIdAsync(id, ct);
        if (employee is null)
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound);
        }

        // The form started from the loaded page: saving over a change made since would remove values nobody saw.
        if (employee.Version != request.Version)
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.VersionConflict);
        }

        IReadOnlyList<string> changed;
        try
        {
            var now = DateTimeOffset.UtcNow;
            changed = employee.CorrectRightToWork(request.WorkRightsStatus!.Value, request.VisaExpiryDate, WorkCalendar.Today(now));
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeDetail>(exception.Error);
        }

        if (changed.Count > 0)
        {
            db.AddEmployeeAction(employee, EmployeeAuditActions.RightToWorkUpdated, actor, DateTimeOffset.UtcNow, string.Join(", ", changed));
            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }

        return Result.Success(await db.BuildDetailAsync(employee, DetailAccess.Of(member), CancellationToken.None));
    }
}
