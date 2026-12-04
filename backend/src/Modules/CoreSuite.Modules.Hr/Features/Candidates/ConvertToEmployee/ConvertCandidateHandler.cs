using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.Candidates.ConvertToEmployee;

public sealed class ConvertCandidateHandler(HrDbContext db, ICurrentUser currentUser, IFieldProtector protector)
{
    /// <summary>
    /// Turns an approved candidate into an employee: creates the employee, hands the candidate's documents over
    /// to it and records the conversion, all in one transaction. Documents are never mandatory.
    /// </summary>
    public async Task<Result<EmployeeResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        // The row is locked for the whole conversion: a second conversion waits and then finds the candidate
        // already converted, and an administrator uploading a document at the same moment either gets it in
        // before (and it is handed over below) or is refused afterwards. No document is left behind.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByIdAsync(id, ct);
        if (candidate is null)
        {
            return Result.Failure<EmployeeResponse>(CandidateErrors.NotFound);
        }

        // Not approved, or converted before: the entity throws and DomainExceptionHandler answers 409.
        var employee = candidate.ConvertToEmployee();

        // Under the email lock (taken after the candidate row, never the other way round) so an employee created
        // for the same address at the same moment is seen. Leaving here rolls the transaction back: no employee.
        await db.LockEmailAsync(employee.Email, ct);
        if (await db.EmployeeHasEmailAsync(protector, employee.Email, null, ct))
        {
            return Result.Failure<EmployeeResponse>(CandidateErrors.EmployeeEmailTaken);
        }

        db.Employees.Add(employee);
        foreach (var document in await db.Documents.Where(row => row.CandidateId == candidate.Id).ToListAsync(ct))
        {
            document.AssignToEmployee(employee.Id);
        }

        // The detail names the employee, so the history says which record the conversion created.
        db.AddCandidateAction(
            candidate, CandidateAuditActions.ConvertedToEmployee, currentUser.RequireUserId(), DateTimeOffset.UtcNow,
            detail: employee.Id.ToString());
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: EmployeeConfiguration.UniqueCandidateIndex,
        })
        {
            // The candidate already has an employee although the row read above did not say so. The lock makes
            // this unreachable for two ordinary requests; the unique index is what guarantees one employee per
            // candidate whatever wrote the other row. Leaving here rolls the whole conversion back.
            return Result.Failure<EmployeeResponse>(Candidate.AlreadyConverted);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(EmployeeResponse.From(employee));
    }
}
