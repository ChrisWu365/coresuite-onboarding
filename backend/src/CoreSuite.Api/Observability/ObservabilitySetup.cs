using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace CoreSuite.Api.Observability;

/// <summary>
/// Sends the API's metrics and logs straight to Prometheus and Loki over OTLP (no Collector). A signal is exported only when
/// its endpoint is configured, so a local run and the test host register nothing and log nothing about it (AC-18.10).
/// </summary>
public static class ObservabilitySetup
{
    public const string MetricsEndpointKey = "OTEL_EXPORTER_OTLP_METRICS_ENDPOINT";

    public const string LogsEndpointKey = "OTEL_EXPORTER_OTLP_LOGS_ENDPOINT";

    public const string ServiceNameKey = "OTEL_SERVICE_NAME";

    public const string ExportIntervalKey = "OTEL_METRIC_EXPORT_INTERVAL";

    public const string VersionKey = "App:Version";

    public const string DefaultServiceName = "coresuite-api";

    public const int DefaultExportIntervalMilliseconds = 15000;

    // The built-in meters only: ASP.NET Core request metrics (route templates, never raw paths), Kestrel, the runtime, and the email counter.
    private static readonly string[] Meters =
    [
        "Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel", "System.Runtime", MeteredEmailMeter,
    ];

    private const string MeteredEmailMeter = SharedKernel.MeteredEmailSender.MeterName;

    /// <summary>The version the API reports: the deployed image tag (<c>App__Version</c>), <c>dev</c> when unset.</summary>
    public static string Version(IConfiguration configuration) =>
        configuration[VersionKey] is { Length: > 0 } version ? version.Trim() : "dev";

    public static WebApplicationBuilder AddCoreSuiteObservability(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuration = builder.Configuration;
        var metricsEndpoint = Endpoint(configuration, MetricsEndpointKey);
        var logsEndpoint = Endpoint(configuration, LogsEndpointKey);
        if (metricsEndpoint is null && logsEndpoint is null)
        {
            return builder;
        }

        var telemetry = builder.Services.AddOpenTelemetry().ConfigureResource(resource => resource
            .AddService(configuration[ServiceNameKey] is { Length: > 0 } name ? name : DefaultServiceName, serviceVersion: Version(configuration)));

        if (metricsEndpoint is not null)
        {
            var interval = ExportInterval(configuration);
            telemetry.WithMetrics(metrics => metrics.AddMeter(Meters).AddOtlpExporter((exporter, reader) =>
            {
                Configure(exporter, metricsEndpoint);
                reader.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = interval;
            }));
        }

        if (logsEndpoint is not null)
        {
            // A tracer with no exporter: its only job is to give every request an activity, so log records carry the trace id (AC-18.4).
            telemetry.WithTracing(tracing => tracing.AddSource("Microsoft.AspNetCore"));
            telemetry.WithLogging(
                // Before the exporter: the tenant id must be on the entry when it is queued.
                logging => logging.AddProcessor(provider => new TenantLogProcessor(provider)).AddOtlpExporter((exporter, processor) =>
                {
                    Configure(exporter, logsEndpoint);
                    // Export runs on its own thread; a full queue drops entries, so a dead Loki costs neither request time nor memory.
                    processor.BatchExportProcessorOptions.MaxQueueSize = 2048;
                }),
                options =>
                {
                    options.IncludeFormattedMessage = true;
                    // ASP.NET Core's request scope carries RequestPath, which holds portal tokens: scopes are never exported.
                    options.IncludeScopes = false;
                    options.ParseStateValues = true;
                });
        }

        return builder;
    }

    // The per-signal endpoint is the full URL (nothing is appended); the setting is always http/protobuf, which both receivers speak.
    private static void Configure(OtlpExporterOptions exporter, Uri endpoint)
    {
        exporter.Endpoint = endpoint;
        exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
    }

    private static Uri? Endpoint(ConfigurationManager configuration, string key) =>
        Uri.TryCreate(configuration[key]?.Trim(), UriKind.Absolute, out var uri) ? uri : null;

    private static int ExportInterval(ConfigurationManager configuration) =>
        int.TryParse(configuration[ExportIntervalKey], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value) && value > 0
            ? value
            : DefaultExportIntervalMilliseconds;
}
