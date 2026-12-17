using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>The log entries of portal requests and of worker turns carry the tenant id, never its name (AC-39.1, AC-29.37).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantLogPortalTests(ApiFactory factory)
{
    private static TenantLogSink Sink => TenantLogHost.Sink;

    [Fact]
    [Trait("AC", "AC-39.1")]
    public async Task A_portal_request_logs_the_links_tenant_id_and_an_unknown_link_logs_none()
    {
        var (_, b) = await factory.TwoTenantsAsync();
        string token;
        using (TenantScopeKit.Working(b.TenantId))
        {
            token = await HsPortalKit.LinkTokenAsync(b.Admin, (await factory.NewEmployeeAsync(b.Admin)).Id);
        }

        using var client = TenantLogHost.Of(factory).CreateClient();
        Sink.Clear();
        using (var response = await client.GetAsync(HsPortalKit.PortalUrl(token)))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var entries = Sink.Take();
        Assert.Contains(entries, entry => entry.TenantId == b.TenantId && entry.Text.Contains("Probe entry", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, entry => entry.Text.Contains("Tenant B", StringComparison.Ordinal));

        using (var response = await client.GetAsync(HsPortalKit.PortalUrl($"never-issued-{Guid.NewGuid():N}")))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        Assert.NotEmpty(Sink.Peek());
        Assert.All(Sink.Take(), entry => Assert.Null(entry.TenantId));
    }

    [Fact]
    [Trait("AC", "AC-39.1")]
    public async Task A_failing_worker_turn_is_logged_with_the_tenant_id_by_exception_type_only()
    {
        var (_, b) = await factory.TwoTenantsAsync();
        // Start the host first: its start-up adds every missing template back, which would undo the deletion below.
        var host = TenantLogHost.Of(factory);
        _ = host.Services;
        try
        {
            using (TenantScopeKit.Working(b.TenantId))
            {
                // The template goes first, so the turn under test fails on it (the worker of this host is off, as in every test host).
                var employee = await factory.NewEmployeeAsync(b.Admin);
                await factory.QueryAsync(db => db.EmailTemplates.Where(row => row.Key == EmailTemplateKey.HsNotification).ExecuteDeleteAsync());
                using var queued = await b.Admin.PostAsync(OutboxKit.EmailUrl(employee.Id), null);
                Assert.Equal(HttpStatusCode.Accepted, queued.StatusCode);
            }

            Sink.Clear();
            await host.Services.GetRequiredService<EmailOutboxTurns>().RunAsync(DateTimeOffset.UtcNow, CancellationToken.None);

            // Only B lacks a template, and only this call takes a turn: exactly one failed turn, and it is B's.
            var failed = Assert.Single(Sink.Take(), entry => entry.Text.Contains("outbox turn failed", StringComparison.Ordinal));
            Assert.Equal(b.TenantId, failed.TenantId);
            Assert.DoesNotContain("Tenant B", failed.Text, StringComparison.Ordinal);
            Assert.DoesNotContain("@", failed.Text, StringComparison.Ordinal);
        }
        finally
        {
            await factory.Services.InitializeHrModuleAsync();
            await factory.DrainOutboxAsync();
        }
    }
}
