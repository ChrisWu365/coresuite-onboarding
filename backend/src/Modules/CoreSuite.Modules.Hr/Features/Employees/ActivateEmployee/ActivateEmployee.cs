using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees.ActivateEmployee;

/// <summary>
/// Activates an employee. <paramref name="OverrideReason"/> (1 to 500 characters, not blank) lets the admin activate
/// although items are unmet; leave it out for a plain activation.
/// </summary>
public sealed record ActivateEmployeeRequest(string? OverrideReason);

public sealed class ActivateEmployeeValidator : AbstractValidator<ActivateEmployeeRequest>
{
    public ActivateEmployeeValidator() =>
        // Null means "no override"; anything else must be a real reason, whether or not it is needed.
        RuleFor(request => request.OverrideReason)
            .Must(reason => reason is null || Employee.IsValidOverrideReason(reason))
            .WithMessage(Employee.OverrideReasonInvalid.Message);
}

public sealed class ActivateEmployeeHandler(HrDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<EmployeeDetail>> HandleAsync(Guid employeeId, ActivateEmployeeRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // Locked before readiness is read: a concurrent H&S assignment holds the employee's share lock until it commits,
        // so this verdict sees its new Pending row. Signed contracts and Acknowledged rows are final.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmployeeByIdAsync(employeeId, ct) is not { } employee)
        {
            return Result.Failure<EmployeeDetail>(EmployeeErrors.NotFound);
        }

        var unmet = await ReadUnmetItemsAsync(employeeId, ct);
        var from = employee.LifecycleStatus;
        try
        {
            employee.Activate(unmet, request.OverrideReason);
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeDetail>(exception.Error);
        }

        // Nothing was overridden when nothing was unmet, so no override is recorded then.
        var reason = unmet.Count > 0 && request.OverrideReason is { } overrideReason
            ? ActivationReadiness.OverrideAuditReason(overrideReason.Trim(), unmet)
            : null;
        db.AddEmployeeTransition(employee, EmployeeAuditActions.Activated, from, actor, DateTimeOffset.UtcNow, reason);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.BuildDetailAsync(employee, ct));
    }

    private async Task<IReadOnlyList<string>> ReadUnmetItemsAsync(Guid employeeId, CancellationToken ct)
    {
        var contractStatuses = await db.Contracts.AsNoTracking()
            .Where(contract => contract.EmployeeId == employeeId)
            .Select(contract => contract.Status)
            .ToListAsync(ct);

        // Only the current version of an active mandatory document counts (AC-06.5).
        var ackStatuses = await db.HsAcknowledgements.AsNoTracking()
            .Where(ack => ack.EmployeeId == employeeId)
            .Join(db.HsDocuments, ack => ack.HsDocumentId, document => document.Id, (ack, document) => new { ack, document })
            .Where(row => row.document.IsMandatory && row.document.IsActive && row.ack.DocumentVersion == row.document.CurrentVersion)
            .Select(row => row.ack.Status)
            .ToListAsync(ct);

        return ActivationReadiness.Evaluate(contractStatuses, ackStatuses);
    }
}
