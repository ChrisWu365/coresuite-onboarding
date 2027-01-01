using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.EmailOutbox;

/// <summary>One email job. It never carries an address: only the recipient's name.</summary>
/// <param name="Id">The job id.</param>
/// <param name="Kind">What the email is; <c>HsLink</c> is a fresh H&amp;S link, <c>OnboardingComplete</c> the completion email of a candidate.</param>
/// <param name="EmployeeId">The employee the email is for; <c>null</c> for a candidate's email.</param>
/// <param name="CandidateId">The candidate the email is for; <c>null</c> for an employee's email.</param>
/// <param name="RecipientName">The recipient's full name (the employee's or the candidate's).</param>
/// <param name="Status"><c>Pending</c> (waiting or retrying), <c>Sent</c>, <c>Failed</c> (gave up after 5 attempts) or <c>Cancelled</c> (a copied link made the email unnecessary).</param>
/// <param name="Attempts">Failed attempts so far.</param>
/// <param name="LastError">Why the last attempt failed and what to do about it, as a sentence to show; empty when none.</param>
/// <param name="CreatedAt">When the job was queued (UTC).</param>
/// <param name="NextAttemptAt">When the sender tries next (UTC).</param>
/// <param name="SentAt">When the email was sent (UTC); empty until then.</param>
public sealed record EmailOutboxItemResponse(
    Guid Id,
    EmailOutboxKind Kind,
    Guid? EmployeeId,
    Guid? CandidateId,
    string RecipientName,
    EmailOutboxStatus Status,
    int Attempts,
    string? LastError,
    DateTimeOffset CreatedAt,
    DateTimeOffset NextAttemptAt,
    DateTimeOffset? SentAt)
{
    internal static EmailOutboxItemResponse From(EmailOutboxItem job, string recipientName) => new(
        job.Id, job.Kind, job.EmployeeId, job.CandidateId, recipientName, job.Status, job.Attempts, FailureText(job.LastError), job.CreatedAt, job.NextAttemptAt, job.SentAt);

    /// <summary>The stored code as a sentence. Rows from before the reasons were stored hold other codes; they are never shown as they are.</summary>
    internal static string? FailureText(string? code) => code switch
    {
        null => null,
        EmailOutboxProcessor.NotEligibleCode => "This employee can no longer receive H&S links because of their status.",
        OnboardingCompleteSender.NotEligibleCode => "The candidate has not finished the onboarding, so there is nothing to send.",
        // The log retries by itself, so it does not tell the reader to.
        nameof(EmailFailureReason.Unavailable) => "The email service did not answer.",
        _ when Enum.TryParse<EmailFailureReason>(code, out var reason) && Enum.IsDefined(reason) => EmailFailures.Describe(reason),
        _ => $"The email could not be sent. {EmailFailures.Describe(EmailFailureReason.Unknown)}",
    };
}

/// <summary>One page of email jobs, newest first.</summary>
/// <param name="Items">The jobs of this page; empty past the last page.</param>
/// <param name="TotalCount">Every job matching the filter.</param>
/// <param name="Page">The requested page, starting at 1.</param>
/// <param name="PageSize">Jobs per page (fixed).</param>
public sealed record EmailOutboxPageResponse(IReadOnlyList<EmailOutboxItemResponse> Items, int TotalCount, int Page, int PageSize);

/// <summary>The outcome of "retry all failed".</summary>
/// <param name="RetriedCount">Failed jobs put back in the queue.</param>
/// <param name="SkippedCount">Failed jobs left as they are: an older failure of an employee whose newest failure was retried, or an employee with a job already pending.</param>
public sealed record RetryFailedEmailsResponse(int RetriedCount, int SkippedCount);

internal static class EmailOutboxErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "email_outbox_not_found", "Email job not found.");

    public static readonly Error AlreadyPending = new(
        ErrorKind.Conflict, "email_already_pending", "An email of this kind is already waiting to be sent to this recipient.");

    public static readonly Error PageInvalid = new(
        ErrorKind.Validation, "page_invalid", "The page must be a whole number from 1 to 1000000.", "page");

    /// <summary>Saves the caller's retries; a queue insert that took the pending slot after the pre-check is a 409, not a 500.</summary>
    public static async Task<Error?> SaveRetriesAsync(this HrDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres
            && EmailOutboxConfiguration.IsPendingConflict(postgres))
        {
            return AlreadyPending;
        }
    }
}
