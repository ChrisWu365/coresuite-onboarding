using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the admin review tests: the three review decisions, the admin upload for a candidate and the lookup of its employees.</summary>
internal static class ReviewTestKit
{
    public const string RequestChanges = "request-changes";

    public const string Approve = "approve";

    public const string Close = "close";

    public static readonly string[] Transitions = [RequestChanges, Approve, Close];

    /// <summary>How long a request is watched while the row is locked: far longer than an unblocked request takes.</summary>
    private static readonly TimeSpan LockHold = TimeSpan.FromSeconds(2);

    /// <summary>The most a request may take once the lock is released, so a hung request fails the test instead of stalling it.</summary>
    private static readonly TimeSpan AfterRelease = TimeSpan.FromSeconds(30);

    /// <summary>The body a transition needs: a reason for the two that take one, nothing for the others.</summary>
    public static object? BodyFor(string transition, string reason = "Phone number is missing a digit.") =>
        transition is RequestChanges or Close ? new { reason } : null;

    public static Task<HttpResponseMessage> PostReviewAsync(HttpClient client, Guid id, string transition, object? body)
    {
        var url = $"{CandidatesUrl}/{id}/{transition}";
        return body is null ? client.PostAsync(url, null) : client.PostAsJsonAsync(url, body);
    }

    /// <summary>The candidate a decision answered with: a request for changes wraps it next to the new link.</summary>
    public static async Task<CandidateDetail> ReadDecisionAsync(HttpResponseMessage response, string transition) =>
        transition == RequestChanges
            ? (await response.Content.ReadFromJsonAsync<RequestChangesResponse>())!.Candidate
            : (await response.Content.ReadFromJsonAsync<CandidateDetail>())!;

    public static async Task<HttpResponseMessage> PostAdminUploadAsync(
        HttpClient client, Guid id, byte[] content, short? documentTypeId, string fileName = "contract.pdf", string contentType = "application/pdf")
    {
        using var form = PortalTestKit.UploadForm(content, documentTypeId, fileName, contentType);
        return await client.PostAsync($"{CandidatesUrl}/{id}/documents", form);
    }

    /// <summary>A candidate created by <paramref name="admin"/> and moved to the given status (without audit rows).</summary>
    public static async Task<(Guid Id, string Token)> NewCandidateInAsync(
        this ApiFactory factory, HttpClient admin, CandidateStatus status, bool wizardComplete = false, bool requireReview = false)
    {
        var created = await CreateAsync(admin, requireReview: requireReview || status is CandidateStatus.PendingReview or CandidateStatus.Closed);
        // Candidates that must be able to submit (again) through the endpoint carry every wizard step first.
        if (wizardComplete)
        {
            await factory.CompleteDetailsAsync(created.Candidate.Id);
        }

        // Active has no shortcut: the candidate is made ready and then activated through the endpoint.
        await factory.MoveToAsync(created.Candidate.Id, status == CandidateStatus.Active ? CandidateStatus.ReadyForActivation : status);
        if (status == CandidateStatus.Active)
        {
            await ActivateOkAsync(admin, created.Candidate.Id);
        }

        return (created.Candidate.Id, TokenOf(created));
    }

    public static Task<List<Employee>> EmployeesOfAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.Employees.AsNoTracking().Where(employee => employee.CandidateId == candidateId).ToListAsync());

    /// <summary>
    /// Sends a request while another transaction holds the candidate's row lock and has changed the candidate
    /// without committing yet. The request must still be waiting when <see cref="LockHold"/> is over; the
    /// transaction is then committed and the response returned. A handler that reads the candidate without
    /// locking it does not wait: it sees the status from before <paramref name="change"/> and answers at once.
    /// </summary>
    public static async Task<HttpResponseMessage> SendWhileRowIsLockedAsync(
        this ApiFactory factory, Guid id, Action<Candidate> change, Func<Task<HttpResponseMessage>> send)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.TenantDb();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var locked = await db.Candidates.FromSql($"SELECT * FROM hr.candidates WHERE id = {id} FOR UPDATE").ToListAsync();
        change(Assert.Single(locked));
        await db.SaveChangesAsync();

        var request = send();
        try
        {
            await BlockedRequest.WaitAsync(request, LockHold);
            Assert.False(request.IsCompleted, "The request finished while another transaction held the candidate's row lock.");
        }
        finally
        {
            // Always released, also when the assertion above fails: the database is shared by the collection.
            await transaction.CommitAsync();
        }

        return await request.WaitAsync(AfterRelease);
    }

    /// <summary>The candidate's audit rows, oldest first.</summary>
    public static Task<List<AuditLog>> AuditLogsAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.AuditLogs.AsNoTracking().Where(log => log.EntityId == candidateId)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());
}
