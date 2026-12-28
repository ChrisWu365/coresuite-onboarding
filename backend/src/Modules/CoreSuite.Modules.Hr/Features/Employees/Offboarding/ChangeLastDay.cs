using System.Globalization;
using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Employees.Offboarding;

/// <summary>The new last day of a running offboarding; the notes stay.</summary>
public sealed record ChangeLastDayRequest([property: JsonRequired] DateOnly OffboardingDate);

public sealed class ChangeLastDayValidator : AbstractValidator<ChangeLastDayRequest>
{
    public ChangeLastDayValidator() =>
        // A missing date binds to the default value.
        RuleFor(request => request.OffboardingDate).NotEqual(default(DateOnly)).WithMessage("Last day is required.");
}

public sealed class ChangeLastDayHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member)
{
    public async Task<Result<EmployeeDetail>> HandleAsync(Guid employeeId, ChangeLastDayRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmployeeByIdAsync(employeeId, ct) is not { } employee)
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound);
        }

        DateOnly? previous;
        try
        {
            previous = employee.ChangeLastDay(request.OffboardingDate, WorkCalendar.Today(DateTimeOffset.UtcNow));
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeDetail>(exception.Error);
        }

        if (previous is { } old)
        {
            db.AddEmployeeAction(
                employee, EmployeeAuditActions.OffboardingDateChanged, actor, DateTimeOffset.UtcNow,
                string.Create(CultureInfo.InvariantCulture, $"{old:yyyy-MM-dd} to {request.OffboardingDate:yyyy-MM-dd}"));
            await db.SaveChangesAsync(ct);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.BuildDetailAsync(employee, DetailAccess.Of(member), ct));
    }
}
