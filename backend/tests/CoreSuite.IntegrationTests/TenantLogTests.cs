using System.Collections.Concurrent;
using System.Net;
using CoreSuite.Api.Observability;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace CoreSuite.IntegrationTests;

/// <summary>Log entries of an admin request carry the tenant id, never its name (AC-29.37).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantLogTests(ApiFactory factory)
{
    private static WebApplicationFactory<Program>? _host;

    private static readonly Lock HostLock = new();

    private static readonly TenantLogSink Sink = new();

    /// <summary>A host with the Loki export switched on (pointing nowhere), so the real processor chain is built, plus a sink after it.</summary>
    private WebApplicationFactory<Program> LogHost()
    {
        lock (HostLock)
        {
            return _host ??= factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("OTEL_EXPORTER_OTLP_LOGS_ENDPOINT", "http://127.0.0.1:9/otlp/v1/logs");
                builder.ConfigureServices(services =>
                {
                    services.AddOpenTelemetry().WithLogging(logging => logging.AddProcessor(Sink));
                    // Admin requests log nothing at Warning on the happy path, so a probe writes the entry the processor decorates.
                    services.Configure<MvcOptions>(options => options.Filters.Add<ProbeFilter>());
                });
            });
        }
    }

    [Fact]
    [Trait("AC", "AC-29.37")]
    public async Task Entries_of_a_tenants_request_carry_its_id_and_never_its_name_and_other_requests_carry_none()
    {
        const string Name = "Quokka Holdings";
        var tenant = await factory.CreateTenantAsync(Name);
        var user = await factory.CreateAdminAsync(tenant);
        var host = LogHost();
        using var client = host.CreateClient();
        using var token = await OAuthFlow.CreateApiClientAsync(factory, user.Email, user.Password, tenant);
        var bearer = token.DefaultRequestHeaders.Authorization;

        // Sign-in used the other host's database too: only entries written by the two requests below count.
        Sink.Clear();
        using (var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/sites"))
        {
            request.Headers.Authorization = bearer;
            request.Headers.Add("X-Tenant-Id", tenant);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var tenantEntries = Sink.Take();
        Assert.Contains(tenantEntries, entry => entry.TenantId == tenant && entry.Text.Contains("Probe entry", StringComparison.Ordinal));
        Assert.DoesNotContain(tenantEntries, entry => entry.Text.Contains(Name, StringComparison.Ordinal));

        using (var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/me"))
        {
            request.Headers.Authorization = bearer;
            request.Headers.Add("X-Tenant-Id", tenant);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        // /me names no tenant of its own: its entries carry none, even though the header was sent.
        Assert.NotEmpty(Sink.Peek());
        Assert.All(Sink.Take(), entry => Assert.Null(entry.TenantId));
    }

    private sealed record Entry(string? TenantId, string Text);

    private sealed class TenantLogSink : BaseProcessor<LogRecord>
    {
        private ConcurrentQueue<Entry> _entries = new();

        public void Clear() => _entries = new ConcurrentQueue<Entry>();

        public IReadOnlyList<Entry> Peek() => [.. _entries];

        public IReadOnlyList<Entry> Take()
        {
            var taken = Peek();
            Clear();
            return taken;
        }

        public override void OnEnd(LogRecord data)
        {
            var attributes = data.Attributes ?? [];
            var tenantId = attributes.FirstOrDefault(pair => pair.Key == TenantLogProcessor.AttributeName).Value as string;
            var text = string.Join('\n', attributes.Select(pair => $"{pair.Key}={pair.Value}").Append(data.FormattedMessage ?? string.Empty));
            _entries.Enqueue(new Entry(tenantId, text));
        }
    }
}

internal sealed partial class ProbeFilter(ILogger<ProbeFilter> logger) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context) => LogProbe();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Probe entry written while handling a request.")]
    private partial void LogProbe();

    public void OnActionExecuted(ActionExecutedContext context)
    {
        // Nothing to do after the action.
    }
}
