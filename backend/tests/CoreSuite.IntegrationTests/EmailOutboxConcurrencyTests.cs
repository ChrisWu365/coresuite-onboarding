using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.HsDocuments.EmailHsLink;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.OutboxKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The sender claims a job with <c>FOR UPDATE SKIP LOCKED</c> and share-locks the employee; the link endpoints share-lock
/// the employee; queuing an email upserts, so it waits for a sender that holds the pending job.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailOutboxConcurrencyTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>Holds <paramref name="lockSql"/> in a second connection while <paramref name="send"/> runs; asserts it waited.</summary>
    private async Task<T> AssertWaitsAsync<T>(string lockSql, Func<Task<T>> send, string because)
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

    private async Task<(HttpClient Admin, Modules.Hr.Features.Employees.EmployeeResponse Employee)> AssignedEmployeeAsync()
    {
        var admin = await AdminAsync();
        var document = await CreateHsOkAsync(admin);
        // Earlier tests leave their jobs due; send them first so the next job handled is this one.
        await factory.DrainOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        return (admin, employee);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task The_sender_skips_a_job_another_sender_holds_instead_of_waiting_for_it()
    {
        var (admin, employee) = await AssignedEmployeeAsync();
        using var _ = admin;
        var job = Assert.Single(await factory.JobsOfAsync(employee.Id));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.email_outbox WHERE id = {job.Id} FOR UPDATE");

        var run = factory.ProcessAsync();
        try
        {
            await BlockedRequest.WaitAsync(run, TimeSpan.FromSeconds(5));
            Assert.True(run.IsCompleted, "The sender waited for a job another transaction was handling.");
            Assert.Equal(0, await run);
            Assert.Empty(factory.SentTo(employee.Email));
        }
        finally
        {
            await transaction.CommitAsync();
        }

        Assert.Equal(1, await factory.ProcessAsync());
        Assert.Single(factory.SentTo(employee.Email));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task The_sender_waits_for_a_change_of_the_employee_before_it_sends()
    {
        var (admin, employee) = await AssignedEmployeeAsync();
        using var _ = admin;

        // NO KEY UPDATE conflicts with FOR SHARE but not with the foreign key's key share, so only the sender's lock waits.
        var handled = await AssertWaitsAsync(
            $"SELECT id FROM hr.employees WHERE id = '{employee.Id}' FOR NO KEY UPDATE",
            () => factory.ProcessAsync(),
            "The sender finished while another transaction was changing the employee.");

        Assert.Equal(1, handled);
        Assert.Equal(EmailOutboxStatus.Sent, Assert.Single(await factory.JobsOfAsync(employee.Id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Regenerating_a_link_waits_for_a_change_of_the_employee()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);

        using var response = await AssertWaitsAsync(
            $"SELECT id FROM hr.employees WHERE id = '{employee.Id}' FOR NO KEY UPDATE",
            () => admin.PostAsync(LinkUrl(employee.Id), null),
            "The link was issued while another transaction was changing the employee.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(await factory.HsLinkOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Queuing_an_email_waits_for_a_change_of_the_employee()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);

        using var response = await AssertWaitsAsync(
            $"SELECT id FROM hr.employees WHERE id = '{employee.Id}' FOR NO KEY UPDATE",
            () => admin.PostAsync(EmailUrl(employee.Id), null),
            "The email was queued while another transaction was changing the employee.");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Single(await factory.JobsOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Queuing_an_email_waits_for_a_sender_that_holds_the_pending_job()
    {
        var (admin, employee) = await AssignedEmployeeAsync();
        using var _ = admin;
        var job = Assert.Single(await factory.JobsOfAsync(employee.Id));

        // The answer must never be a job the sender is about to mark sent: the upsert waits for its outcome.
        using var response = await AssertWaitsAsync(
            $"SELECT id FROM hr.email_outbox WHERE id = '{job.Id}' FOR UPDATE",
            () => admin.PostAsync(EmailUrl(employee.Id), null),
            "The email was queued while a sender held the pending job.");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Single(await factory.JobsOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task Queuing_an_email_while_the_pending_job_becomes_sent_answers_with_a_new_job()
    {
        var (admin, employee) = await AssignedEmployeeAsync();
        using var _ = admin;
        var old = Assert.Single(await factory.JobsOfAsync(employee.Id));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // The sender's position: it holds the job and has fired the transition, but has not committed yet.
        var held = (await db.EmailOutbox.FromSql($"SELECT * FROM hr.email_outbox WHERE id = {old.Id} FOR UPDATE").ToListAsync()).Single();
        held.MarkSent(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();

        var request = admin.PostAsync(EmailUrl(employee.Id), null);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The email was queued while a sender was finishing the pending job.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var jobId = (await response.Content.ReadFromJsonAsync<HsLinkEmailQueuedResponse>())!.JobId;
        Assert.NotEqual(old.Id, jobId);
        var jobs = await factory.JobsOfAsync(employee.Id);
        Assert.Equal(2, jobs.Count);
        Assert.Equal(EmailOutboxStatus.Sent, jobs.Single(job => job.Id == old.Id).Status);
        Assert.Equal(EmailOutboxStatus.Pending, jobs.Single(job => job.Id == jobId).Status);
    }
}
