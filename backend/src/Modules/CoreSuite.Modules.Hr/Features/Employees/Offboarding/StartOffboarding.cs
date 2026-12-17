using System.Globalization;
using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Employees.Offboarding;

/// <summary>Starts an employee's offboarding. <paramref name="Notes"/> are optional (at most 2000 characters) and stored encrypted.</summary>
public sealed record StartOffboardingRequest([property: JsonRequired] DateOnly OffboardingDate, string? Notes);

public sealed class StartOffboardingValidator : AbstractValidator<StartOffboardingRequest>
{
    public StartOffboardingValidator()
    {
        // A missing date binds to the default value.
        RuleFor(request => request.OffboardingDate).NotEqual(default(DateOnly)).WithMessage("Offboarding date is required.");
        RuleFor(request => request.Notes)
            .MaximumLength(Employee.OffboardingNotesMaxLength)
            .WithMessage($"Notes must be at most {Employee.OffboardingNotesMaxLength} characters.");
    }
}

public sealed class StartOffboardingHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member)
{
    public async Task<Result<EmployeeDetail>> HandleAsync(Guid employeeId, StartOffboardingRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmployeeByIdAsync(employeeId, ct) is not { } employee)
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound);
        }

        var from = employee.LifecycleStatus;
        try
        {
            employee.StartOffboarding(request.OffboardingDate, request.Notes, WorkCalendar.Today(DateTimeOffset.UtcNow));
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeDetail>(exception.Error);
        }

        // The notes may hold personal data, so only the date reaches the audit log.
        db.AddEmployeeTransition(
            employee, EmployeeAuditActions.OffboardingStarted, from, actor, DateTimeOffset.UtcNow,
            request.OffboardingDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.BuildDetailAsync(employee, DetailAccess.Of(member), ct));
    }
}
