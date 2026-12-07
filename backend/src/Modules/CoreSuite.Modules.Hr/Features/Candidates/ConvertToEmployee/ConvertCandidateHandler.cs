using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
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

        // Not convertible, or converted before: the entity throws and DomainExceptionHandler answers 409.
        var from = candidate.Status;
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

        // The agreement moves to the employee as it is (Sent, candidate link kept); locked after the candidate row.
        var actor = currentUser.RequireUserId();
        var now = DateTimeOffset.UtcNow;
        foreach (var contract in await db.LockUnassignedContractsOfCandidateAsync(candidate.Id, ct))
        {
            contract.AssignToEmployee(employee.Id);
            db.AuditLogs.Add(new AuditLog(
                AuditLog.ContractEntity, contract.Id, ContractAuditActions.AssignedToEmployee, contract.Status.ToString(),
                contract.Status.ToString(), employee.Id.ToString(), actor, now));
        }

        // The detail names the employee, so the history says which record the conversion created. One microsecond after
        // the agreement rows (what the column keeps): the activity feed orders by time, and ids made in the same
        // millisecond do not say which came first, so the conversion is reliably the latest event.
        db.AddCandidateTransition(
            candidate, CandidateAuditActions.ConvertedToEmployee, from, actor, now.AddTicks(TimeSpan.TicksPerMicrosecond), employee.Id.ToString());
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
