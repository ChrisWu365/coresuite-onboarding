using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>The employee an activation answers with. <see cref="AlreadyActivated"/>: it existed and nothing was written.</summary>
public sealed record ActivatedCandidate(Employee Employee, bool AlreadyActivated, bool EmailQueued);

/// <summary>A candidate row that could be seen, with the employee it has, if any.</summary>
public sealed record ConvertedRead(Guid? EmployeeId);

/// <summary>
/// One attempt: how long it waits for a lock, and what it was about to save, so a caller whose COMMIT failed can tell
/// whether the employee it finds afterwards is the one of this attempt.
/// </summary>
public sealed class ActivationAttempt
{
    /// <summary>The longest wait for each lock; null keeps the timeout of every request.</summary>
    public TimeSpan? LockTimeout { get; init; }

    public Guid? EmployeeId { get; set; }

    public bool EmailQueued { get; set; }
}

/// <summary>The activation of one candidate, the same code for the single and the bulk request.</summary>
public sealed class CandidateActivation(HrDbContext db, ICurrentUser currentUser, IFieldProtector protector)
{
    /// <summary>
    /// Turns a <c>ReadyForActivation</c> candidate into an <c>Active</c> employee: creates it, hands over the documents and
    /// the agreement, records the onboarding H&amp;S results and assigns what is newer, all in one transaction of its own. A
    /// candidate that already has an employee answers with it and writes nothing.
    /// </summary>
    public async Task<Result<ActivatedCandidate>> ActivateAsync(Guid id, ActivationAttempt attempt, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        var now = DateTimeOffset.UtcNow;

        // Lock order: candidate row, email lock, the former employee (key share), the candidate's agreements, H&S document
        // rows, link queue. The candidate row is held for the whole activation: a second activation waits and then finds the
        // employee (nothing written), and a portal write or an admin upload at the same moment either lands before (and
        // moves below) or is refused afterwards.
        await using var transaction = await BeginAsync(attempt.LockTimeout, ct);
        if (await db.LockCandidateByIdAsync(id, ct) is not { } candidate)
        {
            return Result.Failure<ActivatedCandidate>(CandidateErrors.NotFound);
        }

        if (candidate.ConvertedEmployeeId is { } existing)
        {
            var found = await db.Employees.AsNoTracking().SingleAsync(row => row.Id == existing, ct);
            return Already(found);
        }

        var today = WorkCalendar.Today(now);
        if (candidate.ActivationRefusal(today) is { } refusal)
        {
            return Result.Failure<ActivatedCandidate>(refusal);
        }

        var from = candidate.Status;
        var employee = candidate.Activate(today);

        // Under the email lock (taken after the candidate row, never the other way round) so an employee created for the
        // same address at the same moment is seen. Leaving here rolls the transaction back: no employee.
        await db.LockEmailAsync(employee.Email, ct);
        if (await db.EmployeeHasEmailAsync(protector, employee.Email, null, ct))
        {
            return Result.Failure<ActivatedCandidate>(CandidateErrors.EmployeeEmailTaken);
        }

        // A returning person: the new record continues their most recent ended one. Locked before any H&S document: an edit
        // of that record may wait for an address another activation holds, and that one must not wait for us in turn.
        if (await LockFormerEmployeeAsync(employee.Email, ct) is { } former)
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
        var completed = await db.CompletedHsVersionsAsync(candidate.Id, ct);
        var documents = await db.LockActivationDocumentsAsync(completed, ct);
        var acknowledged = db.AcknowledgeOnboardingResults(employee, completed, clock);
        db.AddEmployeeTransition(employee, EmployeeAuditActions.Activated, Employee.InitialLifecycleStatus, actor, clock.Next());

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (Violates(exception, EmployeeConfiguration.UniqueCandidateIndex))
        {
            // The candidate already has an employee although the row read above did not say so. The lock makes this
            // unreachable for two ordinary requests; the unique index guarantees one employee per candidate whatever
            // wrote the other row, and the second request is a repeat: it answers with that employee.
            return await AfterLostRaceAsync(transaction, candidate, ct);
        }
        catch (DbUpdateException exception) when (Violates(exception, EmployeeConfiguration.UniqueEmailIndex))
        {
            // The email lock makes this unreachable for two ordinary requests; the unique index still refuses whatever
            // wrote the other employed row. Leaving here rolls the activation back.
            return Result.Failure<ActivatedCandidate>(CandidateErrors.EmployeeEmailTaken);
        }
        catch (DbUpdateException exception) when (Violates(exception, EmployeeConfiguration.UniquePreviousEmployeeIndex))
        {
            // Another hire linked the same former record after it was read above. The email lock makes this unreachable
            // for two activations of one address; the unique index covers a former record whose address was edited
            // meanwhile. Nothing is stored (leaving rolls the transaction back) and the admin may try again.
            return Result.Failure<ActivatedCandidate>(CandidateErrors.FormerEmployeeRehired);
        }

        // The employee row exists now, so the set-based H&S rows (foreign key) can follow, inside the same transaction.
        var queued = await db.AssignNewerHsDocumentsAsync(employee, documents, acknowledged, actor, clock, ct);
        db.AddCandidateTransition(candidate, CandidateAuditActions.Activated, from, actor, clock.Next(), employee.Id.ToString());
        await db.SaveChangesAsync(ct);
        (attempt.EmployeeId, attempt.EmailQueued) = (employee.Id, queued);

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(new ActivatedCandidate(employee, false, queued));
    }

    /// <summary>
    /// The candidate's employee read under a share lock of the candidate row, so a COMMIT that the old connection is still
    /// finishing is waited for. Null when the row is not visible, which says nothing about an employee: candidates are not
    /// deleted singly, so the connection is then not the one it should be.
    /// </summary>
    public async Task<ConvertedRead?> ReadConvertedAsync(Guid id, TimeSpan? lockTimeout, CancellationToken ct)
    {
        await using var transaction = await BeginAsync(lockTimeout, ct);
        var candidate = await db.LockCandidateForUseAsync(id, ct);
        return candidate is null ? null : new ConvertedRead(candidate.ConvertedEmployeeId);
    }

    private async Task<IDbContextTransaction> BeginAsync(TimeSpan? lockTimeout, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct);
        if (lockTimeout is { } limit)
        {
            // SET LOCAL lock_timeout as a parameter: it ends with the transaction.
            var milliseconds = $"{(long)limit.TotalMilliseconds}ms";
            await db.Database.ExecuteSqlAsync($"SELECT set_config('lock_timeout', {milliseconds}, true)", ct);
        }

        return transaction;
    }

    // The record may change while its lock is waited for; then it no longer matches and the choice is made again.
    private async Task<Guid?> LockFormerEmployeeAsync(string email, CancellationToken ct)
    {
        var fingerprint = protector.FingerprintOf(email);
        while (await db.FormerEmployeeIdAsync(fingerprint, ct) is { } former)
        {
            if (await db.LockFormerEmployeeForLinkAsync(former, fingerprint, ct))
            {
                return former;
            }
        }

        return null;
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

    private async Task<Result<ActivatedCandidate>> AfterLostRaceAsync(
        IDbContextTransaction transaction, Candidate candidate, CancellationToken ct)
    {
        await transaction.RollbackAsync(CancellationToken.None);
        db.ChangeTracker.Clear();
        var winner = await db.Employees.AsNoTracking().SingleOrDefaultAsync(row => row.CandidateId == candidate.Id, ct);
        return winner is null
            ? Result.Failure<ActivatedCandidate>(Candidate.AlreadyConverted)
            : Already(winner);
    }

    private static Result<ActivatedCandidate> Already(Employee employee) =>
        Result.Success(new ActivatedCandidate(employee, true, false));

    private static bool Violates(DbUpdateException exception, string index) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation
        && violation.ConstraintName == index;
}
