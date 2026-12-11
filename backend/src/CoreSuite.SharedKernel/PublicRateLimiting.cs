using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Throttles the public (candidate portal) endpoints per client IP. The secret in the link makes guessing
/// infeasible; this stops invalid-token probing and repeated 10 MB uploads against a valid link. Saving the wizard
/// steps has its own, larger budget: one candidate makes about seven requests, and workers on one site's Wi-Fi or a
/// carrier NAT share an address, so the stricter lookup limit would lock them out of their own forms. The same budget
/// covers the candidate portal's in-journey reads (agreement, induction and the signed PDFs): they need a valid link,
/// and the induction makes many of them per candidate. The entry lookup, summary and resend stay on the lookup budget.
/// Administrator endpoints are authenticated and are not limited.
/// </summary>
public static partial class PublicRateLimiting
{
    public const string LookupPolicy = "public-lookup";

    public const string UploadPolicy = "public-upload";

    /// <summary>
    /// The wizard step saves, the submission and the candidate portal's in-journey reads (agreement, induction, signed PDFs):
    /// all need a valid link, so the budget is larger; guessing a token stays infeasible with its 256 bits of entropy.
    /// </summary>
    public const string WritePolicy = "public-write";

    public const int DefaultLookupsPerMinute = 30;

    public const int DefaultUploadsPerMinute = 10;

    public const int DefaultWritesPerMinute = 120;

    public const int MaxPerMinute = 100000;

    /// <summary>
    /// The limits come from <c>RateLimiting:LookupsPerMinute</c> / <c>UploadsPerMinute</c> / <c>WritesPerMinute</c> so the
    /// integration tests can use small ones; nothing sets them in production, which keeps the defaults above.
    /// </summary>
    public static IServiceCollection AddPublicRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var lookups = Limit(configuration, "RateLimiting:LookupsPerMinute", DefaultLookupsPerMinute);
        var uploads = Limit(configuration, "RateLimiting:UploadsPerMinute", DefaultUploadsPerMinute);
        var writes = Limit(configuration, "RateLimiting:WritesPerMinute", DefaultWritesPerMinute);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(LookupPolicy, context => PartitionByClient(context, lookups));
            options.AddPolicy(UploadPolicy, context => PartitionByClient(context, uploads));
            options.AddPolicy(WritePolicy, context => PartitionByClient(context, writes));
            options.OnRejected = WriteRejectionAsync;
        });
        return services;
    }

    // A misconfigured value fails startup instead of being clamped: a silently weakened limit is worse than a stopped deploy.
    private static int Limit(IConfiguration configuration, string key, int fallback)
    {
        var raw = configuration[key];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value is < 1 or > MaxPerMinute)
        {
            throw new InvalidOperationException($"Configuration '{key}' must be a whole number from 1 to {MaxPerMinute}, but was '{raw}'.");
        }

        return value;
    }

    // The address is already the real client's: forwarded headers run first and only a trusted proxy can set it.
    private static RateLimitPartition<string> PartitionByClient(HttpContext context, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });

    private static async ValueTask WriteRejectionAsync(OnRejectedContext rejected, CancellationToken ct)
    {
        var context = rejected.HttpContext;
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        // The limiter runs before MVC, so the controllers' [NoStore] filter never sees this response.
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        // The route template (never the raw path, which holds the portal token) says which endpoint is being hammered.
        var endpoint = context.GetEndpoint();
        var policy = endpoint?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName ?? "unknown";
        var route = (endpoint as RouteEndpoint)?.RoutePattern.RawText ?? "unknown";
        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        LogRejected(context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(PublicRateLimiting).FullName!), policy, route, clientIp);

        await context.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Detail = "Too many requests. Please wait a minute and try again." },
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rate limit {Policy} rejected a request to {Route} from client {ClientIp}.")]
    private static partial void LogRejected(ILogger logger, string policy, string route, string clientIp);
}
