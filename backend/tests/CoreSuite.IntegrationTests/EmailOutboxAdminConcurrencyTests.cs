using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmailOutboxAdminKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The retry endpoints lock the failed job (or every failed job) and handle a queue insert that takes the pending slot
/// between their check and their save.
/// </summary>
[Collection(SharedApiDefinition.Name)]
[Trait("AC", "AC-05.21")]
public class EmailOutboxAdminConcurrencyTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>Holds <paramref name="lockSql"/> in a second connection while <paramref name="send"/> runs; asserts it waited.</summary>
    private async Task<HttpResponseMessage> AssertWaitsAsync(string lockSql, Func<Task<HttpResponseMessage>> send, string because)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync(lockSql);

        var request = send();
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, because);
        }
        finally
        {
            await transaction.CommitAsync();
        }

        return await request.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task Retrying_a_job_waits_for_the_row_lock_of_the_job()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var id = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);

        // KEY SHARE conflicts only with the handler's FOR UPDATE, not with its own UPDATE of the status column.
        using var response = await AssertWaitsAsync(
            $"SELECT id FROM hr.email_outbox WHERE id = '{id}' FOR KEY SHARE",
            () => admin.PostAsync(RetryUrl(id), null),
            "The retry finished while another transaction held the job's lock.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(EmailOutboxStatus.Pending, (await factory.JobAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-05.22")]
    public async Task Retry_all_waits_for_the_row_lock_of_a_failed_job()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var id = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);

        using var response = await AssertWaitsAsync(
            $"SELECT id FROM hr.email_outbox WHERE id = '{id}' FOR KEY SHARE",
            () => admin.PostAsync($"{Url}/retry-failed", null),
            "The retry-all finished while another transaction held a failed job's lock.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(EmailOutboxStatus.Pending, (await factory.JobAsync(id)).Status);
    }

    /// <summary>
    /// A transaction that queued a pending job for the employee but has not committed: the handler's check does not see
    /// it, so its save meets the partial unique index once that transaction commits.
    /// </summary>
    private async Task<HttpResponseMessage> SendWhilePendingJobIsBeingQueuedAsync(Guid employeeId, Func<Task<HttpResponseMessage>> send)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.EmailOutbox.Add(EmailOutboxItem.Create(EmailOutboxKind.HsLink, employeeId, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();

        var request = send();
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The retry did not wait for the competing insert.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        return await request.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task A_pending_job_queued_after_the_check_makes_a_retry_a_409_not_a_500()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var id = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow.AddMinutes(-1));

        using var response = await SendWhilePendingJobIsBeingQueuedAsync(employee.Id, () => admin.PostAsync(RetryUrl(id), null));

        await AssertConflictAsync(response, "already waiting to be sent");
        Assert.Equal(EmailOutboxStatus.Failed, (await factory.JobAsync(id)).Status);
        Assert.Empty(await factory.RetryAuditAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.22")]
    public async Task A_pending_job_queued_after_the_check_makes_retry_all_a_409_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var raced = await factory.NewEmployeeAsync(admin);
        var other = await factory.NewEmployeeAsync(admin);
        var now = DateTimeOffset.UtcNow;
        var racedJob = await factory.AddJobAsync(raced.Id, EmailOutboxStatus.Failed, now.AddMinutes(-2));
        var otherJob = await factory.AddJobAsync(other.Id, EmailOutboxStatus.Failed, now.AddMinutes(-1));

        using var response = await SendWhilePendingJobIsBeingQueuedAsync(raced.Id, () => admin.PostAsync($"{Url}/retry-failed", null));

        await AssertConflictAsync(response, "already waiting to be sent");
        Assert.Equal(EmailOutboxStatus.Failed, (await factory.JobAsync(racedJob)).Status);
        Assert.Equal(EmailOutboxStatus.Failed, (await factory.JobAsync(otherJob)).Status);
        Assert.Empty(await factory.RetryAuditAsync(raced.Id));
        Assert.Empty(await factory.RetryAuditAsync(other.Id));
    }
}
