using System.Linq.Expressions;
using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.Employees.UpdateEmployee;

/// <summary>
/// Whole-object replace: an optional field that is null, missing or blank is cleared. Exception: without
/// <c>sensitive_data.read</c>, a null <c>dateOfBirth</c> or <c>address</c> keeps the stored value, and a non-null one is
/// refused with 403 <c>permission_denied</c>. <c>KeepPersonalDetails</c> is required: a request without it is 400, so a client
/// that does not know the flag cannot erase the two values by leaving it out. True keeps both stored values whatever the caller
/// may read: a form that did not offer the two fields sends true, so a permission granted while the form was open cannot turn
/// "not offered" into "clear". True together with a non-null <c>dateOfBirth</c> or <c>address</c> is 400. A changed
/// <c>email</c> (more than case or surrounding spaces) needs <c>pay.read</c> and <c>sensitive_data.read</c>, otherwise 403
/// <c>permission_denied</c>, because contracts are sent to that address.
/// </summary>
public sealed record UpdateEmployeeRequest(
    string FullName,
    string Email,
    string PositionTitle,
    DateOnly? StartDate,
    DateOnly? DateOfBirth,
    string? Phone,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship,
    [property: JsonRequired] bool KeepPersonalDetails);

public sealed class UpdateEmployeeValidator : AbstractValidator<UpdateEmployeeRequest>
{
    public const int MaxAgeYears = 120;

    public UpdateEmployeeValidator()
    {
        RuleFor(request => request.FullName)
            .NotEmpty().WithMessage("Full name is required.")
            .MaximumLength(Employee.NameMaxLength).WithMessage($"Full name must be at most {Employee.NameMaxLength} characters.");
        RuleFor(request => request.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(Employee.EmailMaxLength).WithMessage($"Email must be at most {Employee.EmailMaxLength} characters.")
            .EmailAddress().WithMessage("Email must be a valid email address.");
        RuleFor(request => request.PositionTitle)
            .NotEmpty().WithMessage("Position title is required.")
            .MaximumLength(Employee.PositionTitleMaxLength)
            .WithMessage($"Position title must be at most {Employee.PositionTitleMaxLength} characters.");
        // Same rule as the candidate's submission; the date is optional here.
        RuleFor(request => request.DateOfBirth)
            .Cascade(CascadeMode.Stop)
            .Must(date => date < Today()).WithMessage("Date of birth must be in the past.")
            .Must(date => date >= Today().AddYears(-MaxAgeYears)).WithMessage($"Date of birth must be within the last {MaxAgeYears} years.")
            .When(request => request.DateOfBirth is not null);
        RuleFor(request => request.KeepPersonalDetails)
            .Must(keep => !keep).WithMessage("Date of birth and address cannot be sent while keeping the stored personal details.")
            .When(request => request.DateOfBirth is not null || request.Address is not null);
        Text(request => request.Phone, "Phone", Employee.PhoneMaxLength);
        Text(request => request.Address, "Address", Employee.AddressMaxLength);
        Text(request => request.EmergencyContactName, "Emergency contact name", Employee.NameMaxLength);
        Text(request => request.EmergencyContactPhone, "Emergency contact phone", Employee.PhoneMaxLength);
        Text(request => request.EmergencyContactRelationship, "Emergency contact relationship", Employee.RelationshipMaxLength);
    }

    // Evaluated on every validation, not once: the validator is a singleton and outlives the day it was created on.
    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    private void Text(Expression<Func<UpdateEmployeeRequest, string?>> field, string label, int maxLength) =>
        RuleFor(field).MaximumLength(maxLength).WithMessage($"{label} must be at most {maxLength} characters.");
}

public sealed class UpdateEmployeeHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member, IFieldProtector protector)
{
    public async Task<Result<EmployeeDetail>> HandleAsync(Guid id, UpdateEmployeeRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // Date of birth and address need sensitive_data.read. Sending one without it is refused before the employee is looked up, so the
        // 403 says nothing about whether the record exists; leaving it out keeps the stored value, because the update replaces the whole
        // record and a missing value would erase it (AC-31.19).
        // KeepPersonalDetails keeps both whatever the caller may read, because the form decided by what it loaded, not by the permission now.
        var mayEditPersonal = member.Has(PermissionKey.SensitiveDataRead) && !request.KeepPersonalDetails;
        if (!member.Has(PermissionKey.SensitiveDataRead) && (request.DateOfBirth is not null || request.Address is not null))
        {
            return Result.Failure<EmployeeDetail>(PermissionErrors.PermissionDenied);
        }

        // Locked for the whole update: two edits of the same employee run one after the other, so the
        // later one replaces the earlier one knowingly (last write wins) instead of interleaving with it.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var employee = await db.LockEmployeeByIdAsync(id, ct);
        if (employee is null)
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound);
        }

        // Contracts go to this address and opening one needs pay.read and sensitive_data.read, so choosing where it goes needs
        // both (AC-35.18). A change of case or surrounding spaces is the same address.
        var emailChanged = PersonEmails.Normalize(request.Email) != PersonEmails.Normalize(employee.Email);
        if (emailChanged && !(member.Has(PermissionKey.PayRead) && member.Has(PermissionKey.SensitiveDataRead)))
        {
            return Result.Failure<EmployeeDetail>(PermissionErrors.PermissionDenied);
        }

        // Only a real change of address needs the cross-table check and its lock; saving the form with the same
        // email (the common case) stays lock-free. The lock comes after the employee row, as in the activation.
        if (emailChanged && await EmailInUseAsync(employee, request.Email, ct))
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.EmailTaken);
        }

        try
        {
            employee.UpdateProfile(
                request.FullName,
                request.Email,
                request.PositionTitle,
                new EmployeeProfile(
                    mayEditPersonal ? request.DateOfBirth : employee.DateOfBirth,
                    request.Phone,
                    mayEditPersonal ? request.Address : employee.Address,
                    request.EmergencyContactName,
                    request.EmergencyContactPhone,
                    request.EmergencyContactRelationship,
                    request.StartDate));
        }
        catch (DomainException exception)
        {
            // The validator covers every rule of UpdateProfile; this is the entity having the last word.
            return Result.Failure<EmployeeDetail>(exception.Error);
        }

        // Records that the profile changed, never to what: the log holds no personal data.
        db.AddEmployeeAction(employee, EmployeeAuditActions.ProfileUpdated, actor, DateTimeOffset.UtcNow);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: EmployeeConfiguration.UniqueEmailIndex,
        })
        {
            // The lock makes this unreachable for two ordinary requests; the unique index still refuses whatever
            // wrote the other row. Leaving here rolls the update back.
            return Result.Failure<EmployeeDetail>(EmployeeErrors.EmailTaken);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);

        // Not cancellable either: the change is committed, so the response must describe it even if the client has gone.
        return Result.Success(await db.BuildDetailAsync(employee, DetailAccess.Of(member), CancellationToken.None));
    }

    /// <summary>
    /// Another employee, or a candidate that is not closed and is not this employee's own source candidate
    /// (which still carries the old address), holds the email. Takes the email lock first so a concurrent change
    /// to the same address is seen.
    /// </summary>
    private async Task<bool> EmailInUseAsync(Employee employee, string email, CancellationToken ct)
    {
        await db.LockEmailAsync(email, ct);
        return await db.EmployeeHasEmailAsync(protector, email, employee.Id, ct)
            || await db.OpenCandidateHasEmailAsync(protector, email, employee.CandidateId, ct);
    }
}
