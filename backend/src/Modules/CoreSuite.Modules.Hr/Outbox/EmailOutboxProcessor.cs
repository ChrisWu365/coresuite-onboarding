using System.Globalization;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>Sends the due email jobs: up to 100 per transaction, in one Resend batch request.</summary>
public sealed partial class EmailOutboxProcessor(
    HrDbContext db, HsLinkService links, IEmailSender emailSender, ILogger<EmailOutboxProcessor> logger)
{
    /// <summary>Stored as the job's last error when the employee left the eligible statuses before the job was sent.</summary>
    public const string NotEligibleCode = "employee_not_eligible";

    /// <summary>
    /// Handles every job that is due at <paramref name="now"/>, <see cref="IEmailSender.MaxBatchSize"/> at a time
    /// (N jobs take ceil(N / 100) requests); returns how many it handled. It ends because every handled job leaves the
    /// due set: sent, or failed with a back-off into the future. A tick therefore drains the whole due backlog in
    /// sequential batches and honours <paramref name="ct"/> between and during them.
    /// </summary>
    public async Task<int> ProcessDueAsync(DateTimeOffset now, CancellationToken ct)
    {
        var handled = 0;
        int batch;
        while ((batch = await ProcessBatchAsync(now, ct)) > 0)
        {
            handled += batch;
        }

        return handled;
    }

    private async Task<int> ProcessBatchAsync(DateTimeOffset now, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        // The claim holds the job rows until the commit, so the send and its outcomes are one unit. A crash after Resend
        // accepted the batch but before the commit resends the whole batch (up to 100 duplicate emails) on the next tick.
        // Links are stored only in this transaction, so the lost batch's links never worked and the resent ones do: the
        // duplicates are noise, never a second valid link.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var jobs = await db.ClaimDueEmailsAsync(now, IEmailSender.MaxBatchSize, ct);
        if (jobs.Count == 0)
        {
            return 0;
        }

        // Share locks (id order): no employee can leave the eligible statuses between this check and the commit.
        var statuses = (await db.LockEmployeesForUseAsync([.. jobs.Select(job => job.EmployeeId)], ct))
            .ToDictionary(employee => employee.Id, employee => employee.Status);
        var eligible = new List<EmailOutboxItem>();
        foreach (var job in jobs)
        {
            if (statuses.TryGetValue(job.EmployeeId, out var status) && HsAcknowledgement.IsEligible(status))
            {
                eligible.Add(job);
            }
            else
            {
                job.AttemptFailed(NotEligibleCode, now);
            }
        }

        if (eligible.Count > 0)
        {
            await SendBatchAsync(eligible, now, ct);
        }

        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return jobs.Count;
    }

    private async Task SendBatchAsync(List<EmailOutboxItem> jobs, DateTimeOffset now, CancellationToken ct)
    {
        var ids = jobs.Select(job => job.EmployeeId).ToList();
        var employees = await db.Employees.AsNoTracking().Where(row => ids.Contains(row.Id))
            .Select(row => new { row.Id, row.FullName, row.Email }).ToDictionaryAsync(row => row.Id, ct);

        // Tokens are made in memory and stored only for accepted emails: a rejected or failed email must not replace
        // the working link the employee already has.
        var templates = await db.LoadEmailTemplatesAsync(ct);
        var prepared = jobs.Select(job => links.Prepare(job.EmployeeId, now)).ToList();
        var messages = jobs.Select((job, index) =>
        {
            var employee = employees[job.EmployeeId];
            return ComposeEmail(templates, employee.FullName, employee.Email, prepared[index].Issued);
        }).ToList();

        IReadOnlyList<BatchEmailResult> results;
        try
        {
            results = await emailSender.SendBatchAsync(messages, ct);
            if (results.Count != jobs.Count)
            {
                throw new InvalidOperationException("The email sender returned a different number of results than emails.");
            }
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // The whole request failed: every job counts one failed attempt and no link is stored.
            var failure = exception.GetType().Name;
            foreach (var job in jobs)
            {
                FailAttempt(job, failure, now);
            }

            return;
        }

        for (var index = 0; index < jobs.Count; index++)
        {
            if (results[index].Accepted)
            {
                await links.StoreAsync(prepared[index], ct);
                jobs[index].MarkSent(now);
            }
            else
            {
                FailAttempt(jobs[index], results[index].Failure!, now);
            }
        }
    }

    private static BatchEmail ComposeEmail(EmailTemplateSet templates, string fullName, string email, IssuedHsLink link)
    {
        var rendered = templates.Render(
            EmailTemplateKey.HsNotification,
            new Dictionary<string, string>
            {
                ["Name"] = fullName,
                ["Link"] = link.Url,
                ["ExpiresAt"] = link.ExpiresAt.ToString(EmailTemplateCatalog.ExpiresAtFormat, CultureInfo.InvariantCulture),
            });
        return new BatchEmail(email, rendered.Subject!, rendered.Body);
    }

    // Only the exception type is kept and logged: Resend error responses can echo the recipient address.
    private void FailAttempt(EmailOutboxItem job, string failure, DateTimeOffset now)
    {
        job.AttemptFailed(failure, now);
        LogNotSent(job.Id, job.Attempts, failure);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Email job {JobId} failed on attempt {Attempts} ({Failure}).")]
    private partial void LogNotSent(Guid jobId, int attempts, string failure);
}
