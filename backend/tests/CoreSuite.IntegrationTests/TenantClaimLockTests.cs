using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The claim of the email worker locks rows with <c>LIMIT</c> and <c>FOR UPDATE SKIP LOCKED</c>: the planner cannot move EF's tenant
/// filter inside it, so only the tenant condition written in the statement keeps another tenant's due jobs unlocked (AC-29.20).
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantClaimLockTests(ApiFactory factory)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    [Fact]
    [Trait("AC", "AC-29.20")]
    public async Task A_turn_of_one_tenant_holds_no_lock_on_the_due_jobs_of_another()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        // Making an employee drains the outbox, so both employees exist before either job does.
        var employeeOfA = await NewEmployeeAsync(a);
        var employeeOfB = await NewEmployeeAsync(b);
        var jobOfA = await AddDueJobAsync(a, employeeOfA, TimeSpan.FromHours(2));
        // The oldest of all, so a claim that ignored the tenant would take it among its first 100.
        var jobOfB = await AddDueJobAsync(b, employeeOfB, TimeSpan.FromDays(30));
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.EmailSender.BeforeSendBatch = async () =>
        {
            reached.TrySetResult();
            await release.Task;
        };

        // A's turn only, stopped after its claim: its transaction holds whatever the claim locked.
        var turn = Task.Run(async () =>
        {
            await using var scope = factory.Services.CreateAsyncScope();
            scope.TenantDb(a.TenantId);
            return await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>().ProcessTurnAsync(DateTimeOffset.UtcNow, CancellationToken.None);
        });
        try
        {
            // A turn that ends before sending (or fails) is shown as what it is, not as a timeout.
            await (await Task.WhenAny(reached.Task, turn)).WaitAsync(Patience);
            Assert.True(reached.Task.IsCompleted, "A's turn ended without sending a batch.");
            await AssertNotLockedAsync(jobOfB);
        }
        finally
        {
            release.TrySetResult();
            factory.EmailSender.BeforeSendBatch = null;
        }

        Assert.True(await turn >= 1);
        Assert.Equal(EmailOutboxStatus.Sent, (await JobAsync(a, jobOfA)).Status);
        Assert.Equal(EmailOutboxStatus.Pending, (await JobAsync(b, jobOfB)).Status);
        await factory.DrainOutboxAsync();
    }

    private async Task<Guid> NewEmployeeAsync(TenantData tenant)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        return (await factory.NewEmployeeAsync(tenant.Admin)).Id;
    }

    private async Task<Guid> AddDueJobAsync(TenantData tenant, Guid employeeId, TimeSpan age)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        return await factory.AddJobAsync(employeeId, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow - age);
    }

    private async Task<EmailOutboxItem> JobAsync(TenantData tenant, Guid id)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        return await factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(row => row.Id == id));
    }

    // NOWAIT fails at once (55P03) when another transaction holds the row, so the test cannot hang on a lock.
    private async Task AssertNotLockedAsync(Guid jobId)
    {
        await using var connection = new NpgsqlConnection(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"));
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = new NpgsqlCommand("SELECT id FROM hr.email_outbox WHERE id = @id FOR UPDATE NOWAIT", connection, transaction);
        command.Parameters.AddWithValue("id", jobId);
        try
        {
            Assert.Equal(jobId, await command.ExecuteScalarAsync());
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.LockNotAvailable)
        {
            Assert.Fail("A's turn locked a due job of tenant B.");
        }
    }
}
