using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.Modules.Hr.SensitiveViews;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.ShowPersonalDetails;

// The log says what was done, so the right to work purpose goes with that card only (AC-56.22).
public sealed class ShowEmployeePersonalDetailsValidator : AbstractValidator<ShowEmployeePersonalDetailsRequest>
{
    public ShowEmployeePersonalDetailsValidator() =>
        RuleFor(request => request.Purpose)
            .Must(purpose => purpose != EmployeeViewPurpose.EditRightToWork)
            .WithMessage("This purpose applies to the right to work details only.")
            .When(request => request.Part != EmployeePersonalPart.RightToWork);
}

/// <summary>
/// Shows one card of an employee's personal details (slice 41). The entry is saved before the answer is built, so when it cannot be
/// saved nothing is returned (AC-41.11). Unknown employee: 404, no entry. The permission is the endpoint's.
/// </summary>
public sealed class ShowEmployeePersonalDetailsHandler(HrDbContext db, ICurrentUser user)
{
    public async Task<Result<EmployeePersonalDetailsResponse>> HandleAsync(Guid id, ShowEmployeePersonalDetailsRequest request, CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (employee is null)
        {
            return Result.Failure<EmployeePersonalDetailsResponse>(EmployeeErrors.NotFound);
        }

        var (item, response) = request.Part switch
        {
            EmployeePersonalPart.PersonalDetails => (SensitiveViewItems.PersonalDetails,
                new EmployeePersonalDetailsResponse(new IdentityValues(employee.DateOfBirth, employee.Address), null, null)),
            EmployeePersonalPart.RightToWork => (SensitiveViewItems.RightToWork,
                new EmployeePersonalDetailsResponse(null, new RightToWorkValues(employee.VisaExpiryDate), null)),
            _ => (SensitiveViewItems.TaxAndBank, new EmployeePersonalDetailsResponse(null, null, new TaxAndBankValues(
                employee.IrdNumber, employee.TaxCode, employee.KiwiSaverStatus, employee.KiwiSaverRate, employee.BankAccount))),
        };

        SensitiveViewPurpose? purpose = request.Purpose switch
        {
            EmployeeViewPurpose.EditProfile => SensitiveViewPurpose.EditProfile,
            EmployeeViewPurpose.EditRightToWork => SensitiveViewPurpose.EditRightToWork,
            _ => null,
        };
        await db.LogViewAsync(user, null, id, true, false, false, item, purpose, ct);
        return Result.Success(response);
    }
}
