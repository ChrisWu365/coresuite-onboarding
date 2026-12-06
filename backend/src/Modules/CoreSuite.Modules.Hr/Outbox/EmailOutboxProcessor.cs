using System.Globalization;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>Sends the due email jobs, one job per transaction.</summary>
public sealed partial class EmailOutboxProcessor(
    HrDbContext db, HsLinkService links, IEmailSender emailSender, ILogger<EmailOutboxProcessor> logger)
{
    public const int BatchSize = 20;

    /// <summary>Stored as the job's last error when the employee left the eligible statuses before the job was sent.</summary>
    public const string NotEligibleCode = "employee_not_eligible";

    /// <summary>Handles up to <see cref="BatchSize"/> jobs that are due at <paramref name="now"/>; returns how many it handled.</summary>
    public async Task<int> ProcessDueAsync(DateTimeOffset now, CancellationToken ct)
    {
        var handled = 0;
        while (handled < BatchSize && await ProcessOneAsync(now, ct))
        {
            handled++;
        }

        return handled;
    }

    private async Task<bool> ProcessOneAsync(DateTimeOffset now, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        // The claim holds the job row until the commit, so the send and its outcome are one unit. A crash between the
        // send and the commit resends once on the next tick: accepted, a second link email is harmless.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.ClaimDueEmailAsync(now, ct) is not { } job)
        {
            return false;
        }

        // Share lock: the employee cannot leave the eligible statuses between this check and the commit.
        var locked = await db.LockEmployeesForUseAsync([job.EmployeeId], ct);
        if (locked.Count == 0 || !HsAcknowledgement.IsEligible(locked[0].Status))
        {
            job.AttemptFailed(NotEligibleCode, now);
        }
        else
        {
            await SendAsync(job, transaction, now, ct);
        }

        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return true;
    }

    private async Task SendAsync(EmailOutboxItem job, IDbContextTransaction transaction, DateTimeOffset now, CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().Where(row => row.Id == job.EmployeeId)
            .Select(row => new { row.FullName, row.Email }).SingleAsync(ct);

        // The new link is issued under a savepoint: a failed send undoes it, so the employee's working link survives.
        await transaction.CreateSavepointAsync("hs_link", ct);
        try
        {
            var link = await links.IssueAsync(job.EmployeeId, now, ct);
            var expires = link.ExpiresAt.ToString("d MMMM yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture);
            var body = $"""
                Hello {employee.FullName},

                Please read and acknowledge your health and safety documents using this personal link:

                {link.Url}

                The link expires on {expires}. Do not share it with anyone.
                """;
            await emailSender.SendAsync(employee.Email, "Your health and safety documents", body, ct);
            job.MarkSent(now);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // Only the exception type is kept and logged: Resend error responses can echo the recipient address.
            var failure = exception.GetType().Name;
            await transaction.RollbackToSavepointAsync("hs_link", CancellationToken.None);
            job.AttemptFailed(failure, now);
            LogNotSent(job.Id, job.Attempts, failure);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Email job {JobId} failed on attempt {Attempts} ({Failure}).")]
    private partial void LogNotSent(Guid jobId, int attempts, string failure);
}
