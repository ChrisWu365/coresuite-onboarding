using System.Globalization;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Outbox;

public sealed partial class EmailOutboxProcessor
{
    /// <summary>
    /// The second transaction of a turn: employees first, then exactly the jobs read before, skipping any that a request holds.
    /// A request that holds an employee and waits for their job can therefore never wait for a sender that waits for that employee.
    /// </summary>
    private async Task<int> SendLinkJobsAsync(int limit, DateTimeOffset now, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var due = await db.EmailOutbox.AsNoTracking()
            .Where(job => job.Kind == EmailOutboxKind.HsLink && job.Status == EmailOutboxStatus.Pending && job.NextAttemptAt <= now)
            .OrderBy(job => job.NextAttemptAt).ThenBy(job => job.Id)
            .Select(job => new { job.Id, job.EmployeeId })
            .Take(limit)
            .ToListAsync(ct);
        if (due.Count == 0)
        {
            return 0;
        }

        // A crash after Resend accepted the batch but before the commit resends the whole batch (up to 100 duplicate emails) on
        // the next tick. Links are stored only in this transaction, so the lost batch's links never worked and the resent ones do.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Share locks (id order): no employee can leave the eligible statuses between this check and the commit.
        var statuses = (await db.LockEmployeesForUseAsync([.. due.Select(job => job.EmployeeId!.Value)], ct))
            .ToDictionary(employee => employee.Id, employee => employee.Status);
        // Taken before the claim: a link copied for a job this turn already holds is then later than the turn's links, and stays
        // (HsLinkService.StoreAsync). The run's own time can be long before the claim.
        var issuedAt = DateTimeOffset.UtcNow;
        issuedAt = now > issuedAt ? now : issuedAt;
        var jobs = await db.ClaimLinkEmailsAsync([.. due.Select(job => job.Id)], now, ct);
        var eligible = new List<EmailOutboxItem>();
        foreach (var job in jobs)
        {
            if (statuses.TryGetValue(job.EmployeeId!.Value, out var status) && HsAcknowledgement.IsEligible(status))
            {
                eligible.Add(job);
            }
            else
            {
                job.AttemptFailed(NotEligibleCode, now);
            }
        }

        try
        {
            if (eligible.Count > 0)
            {
                await SendBatchAsync(eligible, now, issuedAt, ct);
            }
        }
        catch (EmailQuotaExceededException)
        {
            LogQuotaUsedUp();
        }

        return await CommitOutcomesAsync(jobs, transaction, ct);
    }

    private async Task SendBatchAsync(List<EmailOutboxItem> jobs, DateTimeOffset now, DateTimeOffset issuedAt, CancellationToken ct)
    {
        var ids = jobs.Select(job => job.EmployeeId!.Value).ToList();
        var employees = await db.Employees.AsNoTracking().Where(row => ids.Contains(row.Id))
            .Select(row => new { row.Id, row.FullName, row.Email }).ToDictionaryAsync(row => row.Id, ct);

        // Tokens are made in memory and stored only for accepted emails: a rejected or failed email must not replace
        // the working link the employee already has.
        var templates = await tenantMail.LoadTemplatesAsync(ct);
        var identity = await tenantMail.IdentityAsync(ct);
        var prepared = jobs.Select(job => links.Prepare(job.EmployeeId!.Value, issuedAt)).ToList();
        var messages = jobs.Select((job, index) =>
        {
            var employee = employees[job.EmployeeId!.Value];
            return ComposeEmail(templates, identity, employee.FullName, employee.Email, prepared[index].Issued);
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
        catch (Exception exception) when (exception is not EmailQuotaExceededException && !ct.IsCancellationRequested)
        {
            // The whole request failed: every job counts one failed attempt and no link is stored.
            LogFailure(EmailFailures.LogDetails(exception));
            var failure = EmailFailures.ReasonOf(exception).ToString();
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
                FailAttempt(jobs[index], results[index].Failure!.Value.ToString(), now);
            }
        }
    }

    private static BatchEmail ComposeEmail(EmailTemplateSet templates, EmailSenderIdentity identity, string fullName, string email, IssuedHsLink link)
    {
        var rendered = templates.Render(
            EmailTemplateKey.HsNotification,
            new Dictionary<string, string>
            {
                ["Name"] = fullName,
                ["Link"] = link.Url,
                ["ExpiresAt"] = link.ExpiresAt.ToString(EmailTemplateCatalog.ExpiresAtFormat, CultureInfo.InvariantCulture),
            });
        return new BatchEmail(nameof(EmailTemplateKey.HsNotification), email, rendered.Subject!, rendered.Body, identity);
    }
}
