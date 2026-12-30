using System.Diagnostics;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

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
            var (outcome, queued) = !names.ContainsKey(id) ? (ActivationOutcome.NotFound, false)
                : people.Count > 0 && watch.Elapsed > limits.Budget ? (ActivationOutcome.NotTried, false)
                : await ActivateOneAsync(id, ct);
            emails += queued ? 1 : 0;
            people.Add(new BulkActivationPerson(id, names.GetValueOrDefault(id), outcome));
        }

        return new BulkActivationResult(people.Count(person => person.Outcome == ActivationOutcome.Done), emails, people);
    }

    private async Task<(ActivationOutcome Outcome, bool EmailQueued)> ActivateOneAsync(Guid id, CancellationToken ct)
    {
        var attempt = new ActivationAttempt { LockTimeout = limits.LockTimeout };
        try
        {
            await ResetAsync();
            var result = await activation.ActivateAsync(id, attempt, ct);
            if (result.IsFailure)
            {
                return (ActivationOutcomes.Of(result.Error), false);
            }

            return result.Value.AlreadyActivated
                ? (ActivationOutcome.AlreadyActivated, false)
                : (ActivationOutcome.Done, result.Value.EmailQueued);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested && IsBusy(exception))
        {
            return (ActivationOutcome.Busy, false);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested && exception is not OperationCanceledException)
        {
            // The type only: the text of a database error can carry personal values.
            LogFailed(logger, id, exception.GetType().Name);
            return await ReadAgainAsync(id, attempt);
        }
    }

    // A clean context for the next read. A transaction whose disposal failed (a dead connection) is let go of, or every
    // later person would meet it.
    private async Task ResetAsync()
    {
        db.ChangeTracker.Clear();
        if (db.Database.CurrentTransaction is not null)
        {
            await db.Database.UseTransactionAsync(null);
        }
    }

    // The error may have come from the COMMIT, so the database is asked what is true.
    private async Task<(ActivationOutcome Outcome, bool EmailQueued)> ReadAgainAsync(Guid id, ActivationAttempt attempt)
    {
        try
        {
            await ResetAsync();
            var employeeId = await activation.ReadConvertedAsync(id, attempt.LockTimeout, CancellationToken.None);
            if (employeeId is null)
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

    private static readonly string[] BusyStates =
        [PostgresErrorCodes.LockNotAvailable, PostgresErrorCodes.DeadlockDetected, PostgresErrorCodes.QueryCanceled];

    // A lock or statement timeout or a deadlock, also wrapped by EF Core: nothing was saved and the person can be tried again.
    private static bool IsBusy(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is PostgresException postgres && BusyStates.Contains(postgres.SqlState))
            {
                return true;
            }
        }

        return false;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The activation of candidate {CandidateId} failed ({Failure}).")]
    private static partial void LogFailed(ILogger logger, Guid candidateId, string failure);

    [LoggerMessage(Level = LogLevel.Error, Message = "Whether candidate {CandidateId} was activated could not be read ({Failure}).")]
    private static partial void LogNotRead(ILogger logger, Guid candidateId, string failure);
}
