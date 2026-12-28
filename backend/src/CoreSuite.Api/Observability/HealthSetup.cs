using CoreSuite.SharedKernel.Database;
using Npgsql;

namespace CoreSuite.Api.Observability;

/// <summary>
/// <c>/api/health</c> says whether the application can work, its database included (readiness, slice 61). The deploy, the outside
/// check, the E2E script and CI ask it. It must never decide about a restart: that would restart the API in a loop while the
/// database is down. A tool that needs such an answer (liveness) gets a route of its own, without checks.
/// </summary>
public static class HealthSetup
{
    public const string Path = "/api/health";

    // The framework writes an entry for every call that finds a problem, and anybody can call the route. DatabaseHealthCheck, the only
    // check, writes one entry when the state changes instead (AC-61.9) and lets no exception through that would now go unseen.
    private const string FrameworkCategory = "Microsoft.Extensions.Diagnostics.HealthChecks";

    public static WebApplicationBuilder AddCoreSuiteHealthCheck(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Logging.AddFilter(FrameworkCategory, LogLevel.None);
        // One instance for the application: it keeps the last result.
        builder.Services.AddSingleton(provider => new DatabaseHealthCheck(
            ct => ConnectAsync(provider.GetRequiredService<IConfiguration>(), ct),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<DatabaseHealthCheck>>()));
        builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
        return builder;
    }

    /// <summary>
    /// Signs in to the database as the application does; PostgreSQL has answered when the connection is open. Not pooled: a pooled
    /// connection that broke when the database restarted would report an outage that is over.
    /// </summary>
    private static async Task ConnectAsync(IConfiguration configuration, CancellationToken ct)
    {
        var settings = new NpgsqlConnectionStringBuilder(configuration[DatabaseSettings.DefaultSetting]) { Pooling = false };
        await using var connection = new NpgsqlConnection(settings.ConnectionString);
        await connection.OpenAsync(ct);
    }
}
