using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.EmailOutbox.RetryEmail;

public sealed class RetryEmailHandler(HrDbContext db, ICurrentUser currentUser)
{
    /// <summary>Puts one <c>Failed</c> job back in the queue, due now with no attempts.</summary>
    public async Task<Result<EmailOutboxItemResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var job = await db.LockEmailOutboxItemAsync(id, ct);
        if (job is null)
        {
            return Result.Failure<EmailOutboxItemResponse>(EmailOutboxErrors.NotFound);
        }

        // After the job: a retry makes a link job Pending again, like a new one, and whoever holds the queue lock never waits for a
        // job. A candidate job needs none.
        if (job.Kind == EmailOutboxKind.HsLink)
        {
            await db.LockHsLinkQueueAsync(ct);
        }

        var now = DateTimeOffset.UtcNow;
        try
        {
            job.Retry(now);
        }
        catch (DomainException exception)
        {
            return Result.Failure<EmailOutboxItemResponse>(exception.Error);
        }

        // The pending slot of (kind, recipient) is taken: a retry would be a second pending email to the same person.
        if (await db.EmailOutbox.AnyAsync(other =>
                other.Id != job.Id && other.Kind == job.Kind && other.EmployeeId == job.EmployeeId && other.CandidateId == job.CandidateId
                && other.Status == EmailOutboxStatus.Pending, ct))
        {
            return Result.Failure<EmailOutboxItemResponse>(EmailOutboxErrors.AlreadyPending);
        }

        if (job.EmployeeId is { } employeeId)
        {
            db.AddEmployeeAction(employeeId, EmployeeAuditActions.HsLinkEmailRetried, actor, now, job.Id.ToString());
        }
        else
        {
            db.AddCandidateAction(job.CandidateId!.Value, CandidateAuditActions.EmailRetried, actor, now, job.Id.ToString());
        }
        if (await db.SaveRetriesAsync(ct) is { } conflict)
        {
            return Result.Failure<EmailOutboxItemResponse>(conflict);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        var name = job.EmployeeId is { } recipientId
            ? await db.Employees.AsNoTracking().Where(employee => employee.Id == recipientId).Select(employee => employee.FullName).SingleAsync(CancellationToken.None)
            : await db.Candidates.AsNoTracking().Where(candidate => candidate.Id == job.CandidateId).Select(candidate => candidate.FullName).SingleAsync(CancellationToken.None);
        return Result.Success(EmailOutboxItemResponse.From(job, name));
    }
}
