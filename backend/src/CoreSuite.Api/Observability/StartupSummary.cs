using CoreSuite.SharedKernel;

namespace CoreSuite.Api.Observability;

/// <summary>The one entry the API writes when it has started: what is running and with which switches, never a secret (AC-18.5).</summary>
public static partial class StartupSummary
{
    /// <summary>Writes the entry; the CI check finds it in Loki by the text "CoreSuite API started".</summary>
    public static void Write(WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(StartupSummary).FullName!);
        var emailOn = app.Services.GetRequiredService<ResendSettings>().ApiKey.Length > 0;
        // Only scheme, host, port and path of the converter are written, never user info.
        var converter = app.Configuration["Gotenberg:Url"]?.Trim();
        var version = ObservabilitySetup.Version(app.Configuration);
        var emailState = emailOn ? "on" : "off";
        var converterUrl = ConverterAddress(converter);
        LogStarted(logger, version, app.Environment.EnvironmentName, emailState, converterUrl);
    }

    /// <summary>The converter address without user info (a URL may carry credentials), query or fragment: scheme, host, port, path.</summary>
    public static string ConverterAddress(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return "not set";
        }

        // SchemeAndServer leaves out the user info; the query and fragment are not asked for.
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped) : "invalid";
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "CoreSuite API started: version {Version}, environment {Environment}, email {EmailState}, PDF converter {ConverterUrl}.")]
    private static partial void LogStarted(ILogger logger, string version, string environment, string emailState, string converterUrl);
}
