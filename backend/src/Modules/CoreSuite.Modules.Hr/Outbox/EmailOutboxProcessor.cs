using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>
/// Sends the due email jobs of one tenant: up to 100 per turn. H&amp;S link jobs go in one Resend batch request; candidate
/// completion jobs go one by one, because each carries attachments.
/// </summary>
public sealed partial class EmailOutboxProcessor(
    HrDbContext db, HsLinkService links, IEmailSender emailSender, EmailQuota quota, TenantMail tenantMail, OnboardingCompleteSender onboardingSender,
    ILogger<EmailOutboxProcessor> logger)
{
    /// <summary>Stored as the job's last error when the employee left the eligible statuses before the job was sent.</summary>
    public const string NotEligibleCode = "employee_not_eligible";

    /// <summary>How many of the jobs the last turn changed were H&amp;S link jobs, which the daily allowance is spent on.</summary>
    public int LinkJobsHandled { get; private set; }

    /// <summary>
    /// One turn of the context's tenant, in two transactions: first the due candidate jobs, then the due H&amp;S link jobs, together at
    /// most <see cref="IEmailSender.MaxBatchSize"/> and, of link jobs, at most what the daily limit allows after the candidate emails.
    /// Every changed job leaves the due set, so repeating turns ends. <see cref="EmailOutboxTurns"/> takes the turns, one tenant
    /// after the other. Lock order: a link job is never held while the sender waits for anything.
    /// </summary>
    public async Task<int> ProcessTurnAsync(DateTimeOffset now, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        if (quota.IsUsedUp(now))
        {
            return 0;
        }

        var candidates = await SendCandidateJobsAsync(now, ct);
        if (candidates.Refused)
        {
            return candidates.Changed;
        }

        var linkLimit = Math.Min(quota.LinkEmailsAllowed(now), IEmailSender.MaxBatchSize - candidates.Claimed);
        LinkJobsHandled = linkLimit > 0 ? await SendLinkJobsAsync(linkLimit, now, ct) : 0;
        return candidates.Changed + LinkJobsHandled;
    }

    // The claim holds the job rows until the commit, so the send and its outcomes are one unit. A crash after Resend accepted an
    // email but before the commit sends it again on the next tick.
    private async Task<(int Claimed, int Changed, bool Refused)> SendCandidateJobsAsync(DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var jobs = await db.ClaimDueCandidateEmailsAsync(now, IEmailSender.MaxBatchSize, ct);
        var refused = false;
        try
        {
            foreach (var job in jobs)
            {
                await SendCandidateJobAsync(job, now, ct);
            }
        }
        catch (EmailQuotaExceededException)
        {
            // The turn stops: the outcomes it already has are committed, the other jobs are untouched and count no attempt.
            LogQuotaUsedUp();
            refused = true;
        }

        return (jobs.Count, await CommitOutcomesAsync(jobs, transaction, ct), refused);
    }

    private async Task<int> CommitOutcomesAsync(List<EmailOutboxItem> jobs, IDbContextTransaction transaction, CancellationToken ct)
    {
        var changed = jobs.Count(job => db.Entry(job).State == EntityState.Modified);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return changed;
    }

    private async Task SendCandidateJobAsync(EmailOutboxItem job, DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            switch (await onboardingSender.SendAsync(job, ct))
            {
                case CompletionSendResult.Sent:
                    job.MarkSent(now);
                    break;
                case CompletionSendResult.Closed:
                    job.Cancel(now);
                    break;
                default:
                    job.AttemptFailed(OnboardingCompleteSender.NotEligibleCode, now);
                    break;
            }
        }
        catch (Exception exception) when (exception is not EmailQuotaExceededException && !ct.IsCancellationRequested)
        {
            LogFailure(EmailFailures.LogDetails(exception));
            FailAttempt(job, EmailFailures.ReasonOf(exception).ToString(), now);
        }
    }

    // Only the name of the reason is kept with the job; the details are in the log.
    private void FailAttempt(EmailOutboxItem job, string failure, DateTimeOffset now)
    {
        job.AttemptFailed(failure, now);
        LogNotSent(job.Id, job.Attempts, failure);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Email job {JobId} failed on attempt {Attempts} ({Failure}).")]
    private partial void LogNotSent(Guid jobId, int attempts, string failure);

    // Once per request to the email service, which can hold 100 jobs.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Queued emails could not be sent: {Details}")]
    private partial void LogFailure(string details);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The email sending limit is used up; queued emails wait.")]
    private partial void LogQuotaUsedUp();
}
