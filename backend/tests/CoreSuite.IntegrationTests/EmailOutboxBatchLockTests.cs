using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>The batch claim skips a job another sender holds and the batch waits for a change of any of its employees.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailOutboxBatchLockTests(ApiFactory factory)
{
    private async Task<(Guid EmployeeId, Guid JobId)> EmployeeWithJobAsync(HttpClient admin)
    {
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        return (employee.Id, await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow.AddMinutes(-1)));
    }

    [Fact]
    [Trait("AC", "AC-07.7")]
    public async Task AC_07_7_The_batch_skips_a_job_another_sender_holds_and_sends_the_rest()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        await factory.ClearOutboxAsync();
        var held = await EmployeeWithJobAsync(admin);
        var free = await EmployeeWithJobAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.email_outbox WHERE id = {held.JobId} FOR UPDATE");
        var requests = factory.EmailSender.BatchRequests;

        var run = factory.ProcessAsync();
        try
        {
            await BlockedRequest.WaitAsync(run, TimeSpan.FromSeconds(5));
            Assert.True(run.IsCompleted, "The sender waited for a job another transaction was handling.");
            Assert.Equal(1, await run);
        }
        finally
        {
            await transaction.CommitAsync();
        }

        Assert.Equal(requests + 1, factory.EmailSender.BatchRequests);
        Assert.Equal(EmailOutboxStatus.Sent, (await factory.JobAsync(free.JobId)).Status);
        var job = await factory.JobAsync(held.JobId);
        Assert.Equal((EmailOutboxStatus.Pending, 0), (job.Status, job.Attempts));
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-07.7")]
    public async Task AC_07_7_The_batch_waits_for_a_change_of_any_employee_in_it()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        await factory.ClearOutboxAsync();
        await EmployeeWithJobAsync(admin);
        var changing = await EmployeeWithJobAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // NO KEY UPDATE conflicts with FOR SHARE but not with the foreign key's key share, so only the sender's lock waits.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {changing.EmployeeId} FOR NO KEY UPDATE");

        var run = factory.ProcessAsync();
        try
        {
            await BlockedRequest.WaitAsync(run, TimeSpan.FromSeconds(2));
            Assert.False(run.IsCompleted, "The batch finished while another transaction was changing one of its employees.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        Assert.Equal(2, await run.WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.Equal(EmailOutboxStatus.Sent, (await factory.JobAsync(changing.JobId)).Status);
    }
}
