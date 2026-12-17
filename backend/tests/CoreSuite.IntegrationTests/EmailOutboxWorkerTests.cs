using CoreSuite.Modules.Hr.Outbox;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The background loop around the processor (the host's own copy is off in the tests).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailOutboxWorkerTests(ApiFactory factory)
{
    private static IConfiguration Settings(bool enabled) =>
        new ConfigurationBuilder().AddInMemoryCollection([new("EmailOutbox:WorkerEnabled", enabled ? "true" : "false")]).Build();

    private async Task<(HttpClient Admin, Guid EmployeeId)> QueuedEmployeeAsync()
    {
        var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var document = await CreateHsOkAsync(admin);
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        return (admin, employee.Id);
    }

    /// <summary>Fails the first tick the way a database outage would, then hands out real scopes.</summary>
    private sealed class FlakyScopeFactory(IServiceScopeFactory inner) : IServiceScopeFactory
    {
        private int _calls;

        public IServiceScope CreateScope() =>
            Interlocked.Increment(ref _calls) == 1 ? throw new InvalidOperationException("The database is down.") : inner.CreateScope();
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task A_tick_that_fails_is_survived_and_the_next_tick_sends_the_queued_email()
    {
        var (admin, employeeId) = await QueuedEmployeeAsync();
        using var _ = admin;
        using var worker = new EmailOutboxWorker(
            new EmailOutboxTurns(new FlakyScopeFactory(factory.Services.GetRequiredService<IServiceScopeFactory>()), NullLogger<EmailOutboxTurns>.Instance), Settings(true), NullLogger<EmailOutboxWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        try
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
            while ((await factory.JobsOfAsync(employeeId)).Single().Status != EmailOutboxStatus.Sent && DateTimeOffset.UtcNow < deadline)
            {
                await Task.Delay(500);
            }
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        Assert.Equal(EmailOutboxStatus.Sent, (await factory.JobsOfAsync(employeeId)).Single().Status);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task A_disabled_worker_ends_at_once_and_sends_nothing()
    {
        var (admin, employeeId) = await QueuedEmployeeAsync();
        using var _ = admin;
        using var worker = new EmailOutboxWorker(
            factory.Services.GetRequiredService<EmailOutboxTurns>(), Settings(false), NullLogger<EmailOutboxWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(EmailOutboxStatus.Pending, (await factory.JobsOfAsync(employeeId)).Single().Status);
    }
}
