using System.Diagnostics;
using CoreSuite.SharedKernel;
using CoreSuite.SharedKernel.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;

public sealed partial class BulkActivateHandler(
    HrDbContext db, CandidateActivation activation, IFieldProtector protector, BulkActivationLimits limits,
    ILogger<BulkActivateHandler> logger)
{
    /// <summary>
    /// The check, or the activation of one person after the other, each in a transaction of their own: nothing is held between
    /// two people, and what happens to one never undoes another.
    /// </summary>
    public async Task<Result<BulkActivationResult>> HandleAsync(BulkActivateRequest request, CancellationToken ct)
    {
        var ids = request.CandidateIds!.Distinct().ToArray();
        return Result.Success(request.ValidateOnly
            ? await db.CheckActivationAsync(ids, protector, ct)
            : await ActivateAsync(ids, ct));
    }

    private async Task<BulkActivationResult> ActivateAsync(Guid[] ids, CancellationToken ct)
    {
        var names = await db.Candidates.AsNoTracking()
            .Where(candidate => ids.Contains(candidate.Id))
            .Select(candidate => new { candidate.Id, candidate.FullName })
            .ToDictionaryAsync(row => row.Id, row => row.FullName, ct);
        var watch = Stopwatch.StartNew();
        List<BulkActivationPerson> people = [];
        var emails = 0;
        foreach (var id in ids)
        {
            // A browser that has gone stops the run here, between two people.
            ct.ThrowIfCancellationRequested();
            var outOfTime = people.Count > 0 && watch.Elapsed > limits.Budget;
            var (outcome, queued) = await OutcomeOfAsync(id, names.ContainsKey(id), outOfTime, ct);
            emails += queued ? 1 : 0;
            people.Add(new BulkActivationPerson(id, names.GetValueOrDefault(id), outcome));
        }

        return new BulkActivationResult(people.Count(person => person.Outcome == ActivationOutcome.Done), emails, people);
    }

    private async Task<(ActivationOutcome Outcome, bool EmailQueued)> OutcomeOfAsync(
        Guid id, bool known, bool outOfTime, CancellationToken ct)
    {
        if (!known)
        {
            return (ActivationOutcome.NotFound, false);
        }

        if (outOfTime)
        {
            return (ActivationOutcome.NotTried, false);
        }

        return await ActivateOneAsync(id, ct);
    }

    private async Task<(ActivationOutcome Outcome, bool EmailQueued)> ActivateOneAsync(Guid id, CancellationToken ct)
    {
        var attempt = new ActivationAttempt { LockTimeout = limits.LockTimeout };
        try
        {
            await ResetAsync();
            var result = await activation.ActivateAsync(id, attempt, ct);
            // The name was read, so the row exists: not finding it now is as unexpected as an error.
            if (result.IsFailure && result.Error == CandidateErrors.NotFound)
            {
                LogFailed(logger, id, nameof(CandidateErrors.NotFound));
                return await ReadAgainAsync(id, attempt);
            }

            if (result.IsFailure)
            {
                return (ActivationOutcomes.Of(result.Error), false);
            }

            return result.Value.AlreadyActivated
                ? (ActivationOutcome.AlreadyActivated, false)
                : (ActivationOutcome.Done, result.Value.EmailQueued);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested && exception.BusyCause() is not null)
        {
            return (ActivationOutcome.Busy, false);
        }
        // Also a cancellation that is not the request's own.
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // The type only: the text of a database error can carry personal values.
            LogFailed(logger, id, exception.GetType().Name);
            return await ReadAgainAsync(id, attempt);
        }
    }

    // A clean context for the next read. A transaction whose disposal failed (a dead connection) is let go of, or every
    // later person would meet it. The connection is closed (nothing to do when it already is), so the next use opens it
    // again and sets the tenant: without it row-level security hides every row.
    private async Task ResetAsync()
    {
        db.ChangeTracker.Clear();
        if (db.Database.CurrentTransaction is not null)
        {
            await db.Database.UseTransactionAsync(null);
        }

        await db.Database.CloseConnectionAsync();
    }

    // The error may have come from the COMMIT, so the database is asked what is true.
    private async Task<(ActivationOutcome Outcome, bool EmailQueued)> ReadAgainAsync(Guid id, ActivationAttempt attempt)
    {
        try
        {
            await ResetAsync();
            var read = await activation.ReadConvertedAsync(id, attempt.LockTimeout, CancellationToken.None);
            if (read is null)
            {
                LogNotRead(logger, id, nameof(CandidateErrors.NotFound));
                return (ActivationOutcome.Unknown, false);
            }

            if (read.EmployeeId is not { } employeeId)
            {
                return (ActivationOutcome.Failed, false);
            }

            return employeeId == attempt.EmployeeId
                ? (ActivationOutcome.Done, attempt.EmailQueued)
                : (ActivationOutcome.AlreadyActivated, false);
        }
        catch (Exception exception)
        {
            LogNotRead(logger, id, exception.GetType().Name);
            return (ActivationOutcome.Unknown, false);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The activation of candidate {CandidateId} failed ({Failure}).")]
    private static partial void LogFailed(ILogger logger, Guid candidateId, string failure);

    [LoggerMessage(Level = LogLevel.Error, Message = "Whether candidate {CandidateId} was activated could not be read ({Failure}).")]
    private static partial void LogNotRead(ILogger logger, Guid candidateId, string failure);
}
