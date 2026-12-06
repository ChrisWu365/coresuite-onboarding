using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.EmailOutbox;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the email outbox admin tests.</summary>
internal static class EmailOutboxAdminKit
{
    public const string Url = "/api/admin/email-outbox";

    public static string RetryUrl(Guid id) => $"{Url}/{id}/retry";

    /// <summary>Removes every job: the database is shared, and these tests count and order the whole outbox.</summary>
    public static Task ClearOutboxAsync(this ApiFactory factory) =>
        factory.QueryAsync(db => db.EmailOutbox.ExecuteDeleteAsync());

    /// <summary>A job in the given status, reached through the entity's state machine (five failed attempts for <c>Failed</c>; <c>Cancelled</c> is a failed job then cancelled).</summary>
    public static Task<Guid> AddJobAsync(this ApiFactory factory, Guid employeeId, EmailOutboxStatus status, DateTimeOffset createdAt) =>
        factory.QueryAsync(async db =>
        {
            var job = EmailOutboxItem.Create(EmailOutboxKind.HsLink, employeeId, createdAt);
            if (status == EmailOutboxStatus.Sent)
            {
                job.MarkSent(createdAt);
            }

            for (var attempt = 0; status is EmailOutboxStatus.Failed or EmailOutboxStatus.Cancelled && attempt < EmailOutboxItem.MaxAttempts; attempt++)
            {
                job.AttemptFailed("ResendException", createdAt);
            }

            if (status == EmailOutboxStatus.Cancelled)
            {
                job.Cancel(createdAt);
            }

            db.EmailOutbox.Add(job);
            await db.SaveChangesAsync();
            return job.Id;
        });

    public static Task<List<AuditLog>> RetryAuditAsync(this ApiFactory factory, Guid employeeId) =>
        factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityId == employeeId && log.Action == EmployeeAuditActions.HsLinkEmailRetried)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());

    public static Task<List<AuditLog>> CancelAuditAsync(this ApiFactory factory, Guid employeeId) =>
        factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityId == employeeId && log.Action == EmployeeAuditActions.HsLinkEmailCancelled)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());

    public static async Task<EmailOutboxPageResponse> ListOkAsync(HttpClient admin, string query = "")
    {
        using var response = await admin.GetAsync($"{Url}{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmailOutboxPageResponse>())!;
    }

    public static async Task<RetryFailedEmailsResponse> RetryFailedOkAsync(HttpClient admin)
    {
        using var response = await admin.PostAsync($"{Url}/retry-failed", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RetryFailedEmailsResponse>())!;
    }

    public static async Task AssertConflictAsync(HttpResponseMessage response, string expectedMessagePart)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(expectedMessagePart, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
