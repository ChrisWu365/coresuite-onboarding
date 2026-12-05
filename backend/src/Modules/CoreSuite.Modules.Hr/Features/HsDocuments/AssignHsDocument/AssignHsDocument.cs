using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.AssignHsDocument;

/// <summary>Who gets the current version: exactly one of <c>employeeIds</c> (1 to 500) or <c>all: true</c>.</summary>
/// <param name="EmployeeIds">The employees to assign; duplicates are ignored.</param>
/// <param name="All">When true, every eligible employee.</param>
public sealed record AssignHsDocumentRequest(Guid[]? EmployeeIds, bool? All);

/// <summary>What the assignment did.</summary>
/// <param name="Version">The document version that was assigned (the current one).</param>
/// <param name="AssignedCount">Employees who got a new <c>Pending</c> row.</param>
/// <param name="AlreadyAssignedCount">Employees who already held a row for this version; nothing changed for them.</param>
/// <param name="EmailsQueued">Link emails newly queued for the sender; an employee with a link email already waiting gets no second one.</param>
public sealed record AssignHsDocumentResponse(int Version, int AssignedCount, int AlreadyAssignedCount, int EmailsQueued);

public sealed class AssignHsDocumentValidator : AbstractValidator<AssignHsDocumentRequest>
{
    public const int MaxEmployees = 500;

    public AssignHsDocumentValidator() =>
        RuleFor(request => request.EmployeeIds).Custom((ids, context) =>
        {
            var all = context.InstanceToValidate.All == true;
            if (all == (ids is not null))
            {
                context.AddFailure("Choose either employeeIds or all.");
            }
            else if (ids is { Length: 0 })
            {
                context.AddFailure("Select at least one employee.");
            }
            else if (ids is { Length: > MaxEmployees })
            {
                context.AddFailure($"Select at most {MaxEmployees} employees at a time.");
            }
        });
}

public sealed class AssignHsDocumentHandler(HrDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<AssignHsDocumentResponse>> HandleAsync(Guid id, AssignHsDocumentRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // Lock order document -> employees, the same as a publish: the document row (FOR UPDATE) serialises assigns and
        // publishes of this document, so an assign cannot miss a concurrent publish; the employees are share-locked
        // (FOR SHARE, in id order), so they cannot leave the eligible statuses before the rows exist.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockHsDocumentByIdAsync(id, ct) is not { } document)
        {
            return Result.Failure<AssignHsDocumentResponse>(HsDocumentErrors.NotFound);
        }

        if (!document.IsActive)
        {
            return Result.Failure<AssignHsDocumentResponse>(HsDocument.Inactive);
        }

        var explicitIds = request.EmployeeIds?.Distinct().Order().ToArray();
        var wanted = explicitIds ?? await EligibleEmployeeIdsAsync(ct);
        var locked = await db.LockEmployeesForUseAsync(wanted, ct);
        if (explicitIds is not null)
        {
            if (locked.Count != explicitIds.Length)
            {
                return Result.Failure<AssignHsDocumentResponse>(HsDocumentErrors.UnknownEmployee);
            }

            // One ineligible employee rejects the whole request: nobody is assigned.
            if (locked.Any(employee => !HsAcknowledgement.IsEligible(employee.Status)))
            {
                return Result.Failure<AssignHsDocumentResponse>(HsDocumentErrors.EmployeeNotEligible);
            }
        }

        // "All" re-checks the status under the lock: an employee who changed since the read is skipped.
        var targets = locked.Where(employee => HsAcknowledgement.IsEligible(employee.Status)).Select(employee => employee.Id).ToList();
        AssignmentOutcome outcome;
        try
        {
            outcome = await db.AssignCurrentVersionAsync(document, targets, actor, DateTimeOffset.UtcNow, ct);
        }
        catch (PostgresException exception) when (HsAcknowledgementConfiguration.IsDuplicateRow(exception))
        {
            // The lock makes this unreachable for ordinary requests; the index guarantees it whatever else writes the table.
            return Result.Failure<AssignHsDocumentResponse>(HsDocumentErrors.AssignmentConflict);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(new AssignHsDocumentResponse(document.CurrentVersion, outcome.Assigned, outcome.AlreadyAssigned, outcome.EmailsQueued));
    }

    private async Task<Guid[]> EligibleEmployeeIdsAsync(CancellationToken ct)
    {
        var statuses = HsAcknowledgement.AllowedStatuses();
        return await db.Employees.AsNoTracking().Where(employee => statuses.Contains(employee.LifecycleStatus))
            .OrderBy(employee => employee.Id).Select(employee => employee.Id).ToArrayAsync(ct);
    }
}
