using System.Collections.Concurrent;
using System.Text;
using CoreSuite.Api.Observability;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;

namespace CoreSuite.UnitTests;

/// <summary>What the API registers and where it sends it (AC-18.1, AC-18.4, AC-18.10), against a local stand-in for Prometheus and Loki.</summary>
public class ObservabilitySetupTests
{
    private sealed record Received(string Path, string? ContentType, string Body);

    private sealed class TraceIdProcessor(ConcurrentQueue<(string Message, string TraceId)> seen) : BaseProcessor<LogRecord>
    {
        public override void OnEnd(LogRecord data) => seen.Enqueue((data.FormattedMessage ?? string.Empty, data.TraceId.ToHexString()));
    }

    private sealed class NoopSender : IEmailSender
    {
        public Task SendAsync(string kind, string to, string subject, string body, CancellationToken ct, IReadOnlyList<EmailAttachment>? attachments = null, EmailSenderIdentity? identity = null) => Task.CompletedTask;

        public Task<IReadOnlyList<BatchEmailResult>> SendBatchAsync(IReadOnlyList<BatchEmail> messages, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<BatchEmailResult>>([]);
    }

    private static WebApplication Build(Action<WebApplicationBuilder>? configure = null, params (string Key, string Value)[] settings)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        foreach (var (key, value) in settings)
        {
            builder.Configuration[key] = value;
        }

        builder.AddCoreSuiteObservability();
        configure?.Invoke(builder);
        var app = builder.Build();
        app.MapGet("/ping", (ILoggerFactory factory) =>
        {
            factory.CreateLogger("PingTest").Log(LogLevel.Warning, default, "Inside a request", null, static (state, _) => state);
            return Results.Ok();
        });
        return app;
    }

    private static Uri AddressOf(WebApplication app) =>
        new(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());

    private static async Task<(WebApplication App, ConcurrentQueue<Received> Seen, Uri BaseUri)> StartCollectorAsync()
    {
        var seen = new ConcurrentQueue<Received>();
        var collector = WebApplication.CreateSlimBuilder();
        collector.WebHost.UseUrls("http://127.0.0.1:0");
        var app = collector.Build();
        app.MapPost("/{**path}", async (HttpContext context) =>
        {
            using var buffer = new MemoryStream();
            await context.Request.Body.CopyToAsync(buffer);
            // Protobuf strings are plain UTF-8, so metric names and log text can be searched for in the body.
            seen.Enqueue(new Received(context.Request.Path.Value!, context.Request.ContentType, Encoding.UTF8.GetString(buffer.ToArray())));
            return Results.Ok();
        });
        await app.StartAsync();
        return (app, seen, AddressOf(app));
    }

    [Fact]
    [Trait("AC", "AC-18.10")]
    public void Without_an_endpoint_nothing_is_registered()
    {
        using var app = Build();

        Assert.Null(app.Services.GetService<MeterProvider>());
        Assert.DoesNotContain(app.Services.GetServices<ILoggerProvider>(), provider => provider.GetType().Name.Contains("OpenTelemetry", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-18.1")]
    [Trait("AC", "AC-18.4")]
    public async Task Metrics_and_logs_go_over_http_protobuf_to_exactly_the_configured_urls_and_carry_the_expected_content()
    {
        var (collector, seen, baseUri) = await StartCollectorAsync();
        await using (collector)
        {
            var app = Build(
                null,
                ("OTEL_EXPORTER_OTLP_METRICS_ENDPOINT", new Uri(baseUri, "/api/v1/otlp/v1/metrics").ToString()),
                ("OTEL_EXPORTER_OTLP_LOGS_ENDPOINT", new Uri(baseUri, "/otlp/v1/logs").ToString()),
                ("OTEL_METRIC_EXPORT_INTERVAL", "100"),
                ("OTEL_SERVICE_NAME", "coresuite-api"));
            await app.StartAsync();
            using (var client = new HttpClient { BaseAddress = AddressOf(app) })
            {
                using var ping = await client.GetAsync("/ping");
                Assert.True(ping.IsSuccessStatusCode);
            }

            // A real email attempt feeds the CoreSuite.Email meter; the log goes through the normal ILogger.
            await new MeteredEmailSender(new NoopSender()).SendAsync("TestExport", "a@example.com", "s", "b", CancellationToken.None);
            app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("ExportTest").Log(LogLevel.Warning, default, "Exported entry 7", null, static (state, _) => state);
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            await app.DisposeAsync();

            Assert.Equal(["/api/v1/otlp/v1/metrics", "/otlp/v1/logs"], seen.Select(item => item.Path).Distinct().Order(StringComparer.Ordinal));
            Assert.All(seen, item => Assert.Equal("application/x-protobuf", item.ContentType));
            var metrics = string.Concat(seen.Where(item => item.Path.EndsWith("metrics", StringComparison.Ordinal)).Select(item => item.Body));
            Assert.Contains("http.server.request.duration", metrics, StringComparison.Ordinal);
            Assert.Contains("dotnet.process.memory.working_set", metrics, StringComparison.Ordinal);
            Assert.Contains("coresuite.email.messages", metrics, StringComparison.Ordinal);
            var logs = string.Concat(seen.Where(item => item.Path.EndsWith("logs", StringComparison.Ordinal)).Select(item => item.Body));
            Assert.Contains("Exported entry 7", logs, StringComparison.Ordinal);
            Assert.Contains("ExportTest", logs, StringComparison.Ordinal);
            // Scopes carry the request path (and so portal tokens): none is exported.
            Assert.DoesNotContain("RequestPath", logs, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("AC", "AC-18.4")]
    public async Task A_log_record_written_inside_a_request_carries_the_requests_trace_id()
    {
        var seen = new ConcurrentQueue<(string Message, string TraceId)>();
        var (collector, _, baseUri) = await StartCollectorAsync();
        await using (collector)
        {
            var app = Build(
                builder => builder.Services.ConfigureOpenTelemetryLoggerProvider(provider => provider.AddProcessor(new TraceIdProcessor(seen))),
                ("OTEL_EXPORTER_OTLP_LOGS_ENDPOINT", new Uri(baseUri, "/otlp/v1/logs").ToString()));
            await app.StartAsync();
            using (var client = new HttpClient { BaseAddress = AddressOf(app) })
            {
                using var ping = await client.GetAsync("/ping");
                Assert.True(ping.IsSuccessStatusCode);
            }

            app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Outside").Log(LogLevel.Warning, default, "Outside a request", null, static (state, _) => state);
            await app.DisposeAsync();
        }

        var inside = Assert.Single(seen, item => item.Message == "Inside a request");
        Assert.Matches("^[0-9a-f]{32}$", inside.TraceId);
        Assert.NotEqual(new string('0', 32), inside.TraceId);
        Assert.Equal(new string('0', 32), Assert.Single(seen, item => item.Message == "Outside a request").TraceId);
    }

    [Fact]
    [Trait("AC", "AC-18.10")]
    public async Task Only_the_signal_with_an_endpoint_is_exported()
    {
        var (collector, seen, baseUri) = await StartCollectorAsync();
        await using (collector)
        {
            var app = Build(null, ("OTEL_EXPORTER_OTLP_LOGS_ENDPOINT", new Uri(baseUri, "/otlp/v1/logs").ToString()));
            await app.StartAsync();
            app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("ExportTest").Log(LogLevel.Warning, default, "Only logs", null, static (state, _) => state);
            await app.DisposeAsync();

            Assert.Equal(["/otlp/v1/logs"], seen.Select(item => item.Path).Distinct());
        }
    }

    [Fact]
    [Trait("AC", "AC-18.5")]
    public void The_version_is_the_image_tag_and_dev_when_unset()
    {
        var builder = WebApplication.CreateSlimBuilder();
        Assert.Equal("dev", ObservabilitySetup.Version(builder.Configuration));
        builder.Configuration["App:Version"] = " 1.2.3 ";
        Assert.Equal("1.2.3", ObservabilitySetup.Version(builder.Configuration));
    }

    [Theory]
    [Trait("AC", "AC-18.5")]
    [InlineData("http://gotenberg:3000", "http://gotenberg:3000/")]
    [InlineData("http://user:secret@gotenberg:3000/convert?token=abc#frag", "http://gotenberg:3000/convert")]
    [InlineData("", "not set")]
    [InlineData(null, "not set")]
    [InlineData("not a url", "invalid")]
    public void The_converter_address_never_carries_user_info_query_or_fragment(string? url, string expected)
    {
        var shown = StartupSummary.ConverterAddress(url);

        Assert.Equal(expected, shown);
        Assert.DoesNotContain("secret", shown, StringComparison.Ordinal);
    }
}
