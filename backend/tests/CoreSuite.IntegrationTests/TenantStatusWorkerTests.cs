using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoreSuite.IntegrationTests;

/// <summary>The email worker and start-up work for a tenant without access (AC-29.29, AC-37.8).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantStatusWorkerTests(ApiFactory factory)
{
    private sealed record Company(string TenantId, HttpClient Admin, Guid EmployeeId, string EmployeeEmail);

    private async Task<Company> NewCompanyAsync()
    {
        var tenant = await factory.CreateTenantAsync();
        // Start-up work for every tenant, as a restart would: the new tenant gets its email templates.
        await factory.Services.InitializeHrModuleAsync();
        var admin = await factory.SignInAsync(await factory.CreateAdminAsync(tenant), tenant);
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        using var working = TenantScopeKit.Working(tenant);
        var employee = await factory.NewEmployeeAsync(admin);
        return new Company(tenant, admin, employee.Id, employee.Email);
    }

    private async Task<Guid> QueueLinkEmailAsync(Company company)
    {
        using var working = TenantScopeKit.Working(company.TenantId);
        using var queued = await company.Admin.PostAsync(OutboxKit.EmailUrl(company.EmployeeId), null);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, queued.StatusCode);
        return (await factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(row => row.EmployeeId == company.EmployeeId && row.Status == EmailOutboxStatus.Pending))).Id;
    }

    private async Task<EmailOutboxItem> JobAsync(Company company, Guid id)
    {
        using var working = TenantScopeKit.Working(company.TenantId);
        return await factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(row => row.Id == id));
    }

    [Fact]
    [Trait("AC", "AC-29.29")]
    public async Task A_suspended_or_expired_tenants_jobs_stay_pending_with_no_attempt_while_another_tenants_are_sent_and_they_go_out_after_access_returns()
    {
        var blockedBy = new (Func<string, Task> Block, Func<string, Task> Lift)[]
        {
            (factory.SuspendAsync, factory.ActivateAsync),
            (factory.ExpireAsync, factory.ClearExpiryAsync),
        };
        foreach (var (block, lift) in blockedBy)
        {
            var blocked = await NewCompanyAsync();
            var other = await NewCompanyAsync();
            var blockedJob = await QueueLinkEmailAsync(blocked);
            var otherJob = await QueueLinkEmailAsync(other);
            await block(blocked.TenantId);

            await factory.DrainOutboxAsync();

            var waiting = await JobAsync(blocked, blockedJob);
            Assert.Equal(EmailOutboxStatus.Pending, waiting.Status);
            Assert.Equal(0, waiting.Attempts);
            Assert.Null(waiting.LastError);
            Assert.Equal(EmailOutboxStatus.Sent, (await JobAsync(other, otherJob)).Status);

            await lift(blocked.TenantId);
            await factory.DrainOutboxAsync();
            Assert.Equal(EmailOutboxStatus.Sent, (await JobAsync(blocked, blockedJob)).Status);
        }
    }

    [Fact]
    [Trait("AC", "AC-29.29")]
    public async Task A_suspension_during_a_long_queue_stops_that_tenant_at_its_next_turn_and_leaves_the_rest_pending()
    {
        var company = await NewCompanyAsync();
        await factory.DrainOutboxAsync();
        var marker = $"suspend-{Guid.NewGuid():N}";
        try
        {
            await factory.AddIneligibleEmployeesWithDueJobsAsync(company.TenantId, company.EmployeeId, 130, marker);
            // The directory is read before each round; the second read finds the tenant suspended.
            var scopes = new SpyScopeFactory(factory.Services.GetRequiredService<IServiceScopeFactory>(), async call =>
            {
                if (call == 2)
                {
                    await factory.SuspendAsync(company.TenantId);
                }
            });

            await new EmailOutboxTurns(scopes, NullLogger<EmailOutboxTurns>.Instance).RunAsync(DateTimeOffset.UtcNow, CancellationToken.None);

            using var working = TenantScopeKit.Working(company.TenantId);
            var untouched = await factory.QueryAsync(db => db.EmailOutbox.CountAsync(row => row.Status == EmailOutboxStatus.Pending && row.Attempts == 0));
            Assert.Equal(30, untouched);
        }
        finally
        {
            await factory.RemoveCopiesAsync(marker);
        }
    }

    [Fact]
    [Trait("AC", "AC-37.8")]
    public async Task Start_up_work_still_covers_a_suspended_tenant_its_templates_and_its_email_fingerprints()
    {
        var company = await NewCompanyAsync();
        await factory.SuspendAsync(company.TenantId);
        using var working = TenantScopeKit.Working(company.TenantId);
        await factory.QueryAsync(db => db.EmailTemplates.Where(row => row.Key == EmailTemplateKey.HsNotification).ExecuteDeleteAsync());
        var employeeId = company.EmployeeId;
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET email_fingerprint = NULL WHERE id = {employeeId}"));
        Assert.Equal("<null>", await EmailFingerprintTests.FingerprintOfAsync(factory, "employees", employeeId));

        await factory.Services.InitializeHrModuleAsync();

        Assert.Equal(1, await factory.QueryAsync(db => db.EmailTemplates.CountAsync(row => row.Key == EmailTemplateKey.HsNotification)));
        var expected = factory.Services.GetRequiredService<IFieldProtector>().Fingerprint(company.EmployeeEmail.Trim().ToLowerInvariant(), "email");
        Assert.Equal(expected, await EmailFingerprintTests.FingerprintOfAsync(factory, "employees", employeeId));
    }
}

/// <summary>Wraps the scope factory so that every read of the tenant directory with access is counted, and a test can act just before it.</summary>
internal sealed class SpyScopeFactory(IServiceScopeFactory inner, Func<int, Task> beforeListing) : IServiceScopeFactory
{
    private int _listings;

    private Task BeforeListingAsync() => beforeListing(Interlocked.Increment(ref _listings));

    public IServiceScope CreateScope() => new Scope(inner.CreateScope(), this);

    private sealed class Scope(IServiceScope inner, SpyScopeFactory owner) : IServiceScope
    {
        public IServiceProvider ServiceProvider { get; } = new Provider(inner.ServiceProvider, owner);

        public void Dispose() => inner.Dispose();
    }

    private sealed class Provider(IServiceProvider inner, SpyScopeFactory owner) : IServiceProvider
    {
        public object? GetService(Type serviceType) =>
            serviceType == typeof(ITenantDirectory) ? new Directory(inner.GetRequiredService<ITenantDirectory>(), owner) : inner.GetService(serviceType);
    }

    private sealed class Directory(ITenantDirectory inner, SpyScopeFactory owner) : ITenantDirectory
    {
        public Task<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken) => inner.ListIdsAsync(cancellationToken);

        public Task<TenantMailProfile?> GetMailProfileAsync(string tenantId, CancellationToken cancellationToken) => inner.GetMailProfileAsync(tenantId, cancellationToken);

        public async Task<IReadOnlyList<string>> ListIdsWithAccessAsync(CancellationToken cancellationToken)
        {
            await owner.BeforeListingAsync();
            return await inner.ListIdsWithAccessAsync(cancellationToken);
        }
    }
}
