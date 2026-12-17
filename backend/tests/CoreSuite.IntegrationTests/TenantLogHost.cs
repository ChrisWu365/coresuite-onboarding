using System.Collections.Concurrent;
using CoreSuite.Api.Observability;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace CoreSuite.IntegrationTests;

internal sealed record LogEntry(string? TenantId, string Text);

/// <summary>
/// One host with the Loki export switched on (pointing nowhere), so the real processor chain is built, plus a sink after it.
/// It is shared by every log test, because each extra host adds a service provider to the process.
/// </summary>
internal static class TenantLogHost
{
    private static WebApplicationFactory<Program>? _host;

    private static readonly Lock HostLock = new();

    public static TenantLogSink Sink { get; } = new();

    public static WebApplicationFactory<Program> Of(ApiFactory factory)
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
}

internal sealed class TenantLogSink : BaseProcessor<LogRecord>
{
    private ConcurrentQueue<LogEntry> _entries = new();

    public void Clear() => _entries = new ConcurrentQueue<LogEntry>();

    public IReadOnlyList<LogEntry> Peek() => [.. _entries];

    public IReadOnlyList<LogEntry> Take()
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
        _entries.Enqueue(new LogEntry(tenantId, text));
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
