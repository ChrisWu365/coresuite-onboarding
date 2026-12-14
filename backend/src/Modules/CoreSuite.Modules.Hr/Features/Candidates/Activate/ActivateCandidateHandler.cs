using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.Candidates.Activate;

public sealed class ActivateCandidateHandler(HrDbContext db, ICurrentUser currentUser, IFieldProtector protector)
{
    /// <summary>
    /// Turns a <c>ReadyForActivation</c> candidate into an <c>Active</c> employee: creates it, hands over the documents and
    /// the agreement, records the onboarding H&amp;S results and assigns what is newer, all in one transaction. A candidate
    /// that already has an employee answers with it and writes nothing.
    /// </summary>
    public async Task<Result<EmployeeResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        var now = DateTimeOffset.UtcNow;

        // Lock order: candidate row, email lock, the candidate's agreements, H&S document rows. The candidate row is held
        // for the whole activation: a second activation waits and then finds the employee (200, nothing written), and a
        // portal write or an admin upload at the same moment either lands before (and moves below) or is refused afterwards.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockCandidateByIdAsync(id, ct) is not { } candidate)
        {
            return Result.Failure<EmployeeResponse>(CandidateErrors.NotFound);
        }

        if (candidate.ConvertedEmployeeId is { } existing)
        {
            return await ExistingAsync(existing, ct);
        }

        Employee employee;
        var from = candidate.Status;
        try
        {
            employee = candidate.Activate(WorkCalendar.Today(now));
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmployeeResponse>(exception.Error);
        }

        // Under the email lock (taken after the candidate row, never the other way round) so an employee created for the
        // same address at the same moment is seen. Leaving here rolls the transaction back: no employee.
        await db.LockEmailAsync(employee.Email, ct);
        if (await db.EmployeeHasEmailAsync(protector, employee.Email, null, ct))
        {
            return Result.Failure<EmployeeResponse>(CandidateErrors.EmployeeEmailTaken);
        }

        // A returning person: the new record continues their most recent ended one. Read under the same email lock, so
        // no other activation of this address can pick it at the same moment.
        if (await db.FormerEmployeeIdAsync(protector.FingerprintOf(employee.Email), ct) is { } former)
        {
            employee.ContinueEmployment(former);
        }

        db.Employees.Add(employee);
        foreach (var document in await db.Documents.Where(row => row.CandidateId == candidate.Id).ToListAsync(ct))
        {
            document.AssignToEmployee(employee.Id);
        }

        // The audit rows of one employee are one microsecond apart (what the column keeps): the history and the activity feed
        // order by time, and ids made in the same millisecond do not say which came first. The candidate's row is the last.
        var clock = new AuditClock(now);
        await MoveAgreementsAsync(candidate, employee, actor, clock, ct);
        var acknowledged = db.AcknowledgeOnboardingResults(employee, await db.CompletedHsVersionsAsync(candidate.Id, ct), clock);
        db.AddEmployeeTransition(employee, EmployeeAuditActions.Activated, Employee.InitialLifecycleStatus, actor, clock.Next());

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
            // The candidate already has an employee although the row read above did not say so. The lock makes this
            // unreachable for two ordinary requests; the unique index guarantees one employee per candidate whatever
            // wrote the other row, and the second request is a repeat: it answers with that employee.
            return await AfterLostRaceAsync(transaction, candidate.Id, ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: EmployeeConfiguration.UniqueEmailIndex,
        })
        {
            // The email lock makes this unreachable for two ordinary requests; the unique index still refuses whatever
            // wrote the other employed row. Leaving here rolls the activation back.
            return Result.Failure<EmployeeResponse>(CandidateErrors.EmployeeEmailTaken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: EmployeeConfiguration.UniquePreviousEmployeeIndex,
        })
        {
            // Another hire linked the same former record after it was read above. The email lock makes this unreachable
            // for two activations of one address; the unique index covers a former record whose address was edited
            // meanwhile. Nothing is stored (leaving rolls the transaction back) and the admin may try again.
            return Result.Failure<EmployeeResponse>(CandidateErrors.FormerEmployeeRehired);
        }

        // The employee row exists now, so the set-based H&S rows (foreign key) can follow, inside the same transaction.
        await db.AssignNewerHsDocumentsAsync(employee, acknowledged, actor, clock, ct);
        db.AddCandidateTransition(candidate, CandidateAuditActions.Activated, from, actor, clock.Next(), employee.Id.ToString());
        await db.SaveChangesAsync(ct);

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(EmployeeResponse.From(employee));
    }

    private async Task MoveAgreementsAsync(Candidate candidate, Employee employee, string actor, AuditClock clock, CancellationToken ct)
    {
        // The signed agreement moves as it is (Signed, its signature row follows by contract id); locked after the candidate row.
        foreach (var contract in await db.LockUnassignedContractsOfCandidateAsync(candidate.Id, ct))
        {
            contract.AssignToEmployee(employee.Id);
            db.AuditLogs.Add(new AuditLog(
                AuditLog.ContractEntity, contract.Id, ContractAuditActions.AssignedToEmployee, contract.Status.ToString(),
                contract.Status.ToString(), employee.Id.ToString(), actor, clock.Next()));
        }
    }

    private async Task<Result<EmployeeResponse>> ExistingAsync(Guid employeeId, CancellationToken ct) =>
        Result.Success(EmployeeResponse.From(await db.Employees.AsNoTracking().SingleAsync(row => row.Id == employeeId, ct)));

    private async Task<Result<EmployeeResponse>> AfterLostRaceAsync(
        IDbContextTransaction transaction, Guid candidateId, CancellationToken ct)
    {
        await transaction.RollbackAsync(CancellationToken.None);
        db.ChangeTracker.Clear();
        var winner = await db.Employees.AsNoTracking().SingleOrDefaultAsync(row => row.CandidateId == candidateId, ct);
        return winner is null
            ? Result.Failure<EmployeeResponse>(Candidate.AlreadyConverted)
            : Result.Success(EmployeeResponse.From(winner));
    }
}
