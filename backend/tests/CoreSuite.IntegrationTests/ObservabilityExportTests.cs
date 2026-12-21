using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// A host whose Prometheus and Loki endpoints point at a closed port (AC-18.10). It also has small public limits, so the 429 entry
/// (AC-18.7) is tested on the same host: every <c>WithWebHostBuilder</c> host builds an EF service provider and more than 20 per
/// process fail, so one host serves both.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class ObservabilityExportTests(ApiFactory factory)
{
    private const int Lookups = 3;

    private static WebApplicationFactory<Program>? _host;

    private static readonly Lock HostLock = new();

    private WebApplicationFactory<Program> DeadExportHost()
    {
        lock (HostLock)
        {
            return _host ??= factory.WithWebHostBuilder(builder =>
            {
                var closed = ClosedPort();
                builder.UseSetting("OTEL_EXPORTER_OTLP_METRICS_ENDPOINT", $"http://127.0.0.1:{closed}/api/v1/otlp/v1/metrics");
                builder.UseSetting("OTEL_EXPORTER_OTLP_LOGS_ENDPOINT", $"http://127.0.0.1:{closed}/otlp/v1/logs");
                builder.UseSetting("OTEL_METRIC_EXPORT_INTERVAL", "200");
                builder.UseSetting("RateLimiting:LookupsPerMinute", Lookups.ToString(System.Globalization.CultureInfo.InvariantCulture));
            });
        }
    }

    private static int ClosedPort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    [Fact]
    [Trait("AC", "AC-18.10")]
    public async Task Requests_and_logging_stay_fast_when_prometheus_and_loki_are_unreachable()
    {
        var host = DeadExportHost();
        using var client = host.CreateClient();
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("ExportFlood");

        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 100; i++)
        {
            using var health = await client.GetAsync("/api/health");
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        }

        // More than the 2,048-entry queue: the surplus is dropped, never awaited.
        for (var i = 0; i < 5000; i++)
        {
            logger.Log(LogLevel.Warning, default, $"Flood entry {i}", null, static (state, _) => state);
        }

        watch.Stop();
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"Took {watch.Elapsed}.");

        // The exporter had time to try (interval 200 ms) and the host still answers.
        await Task.Delay(TimeSpan.FromSeconds(1));
        using var after = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-18.10")]
    public async Task The_email_outbox_sends_its_jobs_promptly_while_the_exporters_are_dead()
    {
        var host = DeadExportHost();
        var email = $"outbox-{Guid.NewGuid():N}@example.com";
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        // The activation queues the candidate's completion email; the dead-export host's processor then sends it.
        await factory.ActivateWorkerAsync(admin, email);

        // Only the default tenant's turns are timed, the same call the worker makes for one tenant (a scope bound to it, then
        // EmailOutboxProcessor.ProcessTurnAsync). EmailOutboxTurns.RunAsync would visit every tenant with access in the shared
        // test database, and its duration grows with the tenants other tests left behind, which is not what AC-18.10 is about.
        // The host starts on first use, and its start-up seeds every tenant in the shared test database; it is started here, before
        // the stopwatch, so the time below is the send alone.
        _ = host.Services;
        var watch = Stopwatch.StartNew();
        var handled = 0;
        int turn;
        do
        {
            await using var scope = host.Services.CreateAsyncScope();
            scope.TenantDb(DefaultTenant.Id);
            turn = await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>().ProcessTurnAsync(DateTimeOffset.UtcNow, CancellationToken.None);
            handled += turn;
        }
        while (turn > 0);

        Assert.True(handled >= 1);

        watch.Stop();
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"Took {watch.Elapsed}.");
        Assert.Contains(factory.EmailSender.Sent, mail => mail.To == email && mail.Kind == "OnboardingComplete");
    }

    [Fact]
    [Trait("AC", "AC-18.7")]
    public async Task A_request_over_the_rate_limit_writes_one_warning_with_policy_route_template_and_client_ip()
    {
        var host = DeadExportHost();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ClientAddressFilter.RemoteIpHeader, "198.51.100.88");
        var token = $"limited-{Guid.NewGuid():N}";
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.GetAsync($"{PortalUrl}/{token}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var capture = factory.Logs.Start();
        using var limited = await client.GetAsync($"{PortalUrl}/{token}");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        var entry = Assert.Single(factory.Logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Values.ContainsKey("Policy"));
        Assert.Equal("public-lookup", entry.Values["Policy"]);
        Assert.Equal("api/public/candidates/{token}", entry.Values["Route"]);
        Assert.Equal("198.51.100.88", entry.Values["ClientIp"]);
        Assert.DoesNotContain(factory.Logs.Entries, item => item.AllText.Contains(token, StringComparison.Ordinal));
    }
}
