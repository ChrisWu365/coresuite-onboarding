using System.Globalization;
using System.Threading.RateLimiting;
using CoreSuite.Api.Pages.Account;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.Api.Auth;

/// <summary>
/// Limits on the account pages (slice 32), per client address and counted for POSTs only: the pages themselves open freely, so a
/// person behind a shared address is never locked out of reading. Sign-in: <c>RateLimiting:SignInsPerMinute</c> (default 20,
/// AC-32.10). Password reset requests: <c>RateLimiting:ResetRequestsPerHour</c> (default 20, AC-32.11). A refused request gets a
/// readable page, not JSON: a person is looking at it. The limit per account (5 wrong passwords) is separate and stays.
/// The invitation page (slice 33, AC-33.14) is limited per address (<c>RateLimiting:InvitationPostsPerMinute</c>, default 20) and per link
/// (<c>RateLimiting:InvitationPostsPerLinkPerMinute</c>, default 10, <see cref="InvitationLinkLimiter"/>: an endpoint can carry one limiter policy only).
/// </summary>
public static partial class AccountRateLimiting
{
    public const string SignInPolicy = "account-sign-in";

    public const string ResetPolicy = "account-reset";

    public const string InvitationPolicy = "account-invitation";

    public const int DefaultSignInsPerMinute = 20;

    public const int DefaultResetRequestsPerHour = 20;

    public const int DefaultInvitationPostsPerMinute = 20;

    public static IServiceCollection AddAccountRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var signIns = PublicRateLimiting.Limit(configuration, "RateLimiting:SignInsPerMinute", DefaultSignInsPerMinute);
        var resets = PublicRateLimiting.Limit(configuration, "RateLimiting:ResetRequestsPerHour", DefaultResetRequestsPerHour);
        var invitations = PublicRateLimiting.Limit(configuration, "RateLimiting:InvitationPostsPerMinute", DefaultInvitationPostsPerMinute);
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(SignInPolicy, new PostsPerAddressPolicy(SignInPolicy, signIns, TimeSpan.FromMinutes(1)));
            options.AddPolicy(ResetPolicy, new PostsPerAddressPolicy(ResetPolicy, resets, TimeSpan.FromHours(1)));
            options.AddPolicy(InvitationPolicy, new PostsPerAddressPolicy(InvitationPolicy, invitations, TimeSpan.FromMinutes(1)));
        });
        // By factory, so the container owns the limiter and disposes it at shutdown (an instance handed in is never disposed).
        services.AddSingleton(_ => new InvitationLinkLimiter(PublicRateLimiting.Limit(configuration, "RateLimiting:InvitationPostsPerLinkPerMinute", InvitationLinkLimiter.DefaultPerMinute)));
        return services;
    }

    private sealed class PostsPerAddressPolicy(string name, int permitLimit, TimeSpan window) : IRateLimiterPolicy<string>
    {
        public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected { get; } = (rejected, ct) => WriteTooManyAsync(rejected, name, ct);

        // The address is already the real client's: forwarded headers run first and only a trusted proxy can set it.
        public RateLimitPartition<string> GetPartition(HttpContext httpContext) => HttpMethods.IsPost(httpContext.Request.Method)
            ? RateLimitPartition.GetFixedWindowLimiter(
                $"{name}|{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, QueueLimit = 0 })
            : RateLimitPartition.GetNoLimiter(name);
    }

    private static async ValueTask WriteTooManyAsync(OnRejectedContext rejected, string policy, CancellationToken ct)
    {
        var context = rejected.HttpContext;
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AccountRateLimiting).FullName!);
        LogRejected(logger, policy, context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        await context.Response.WriteAsync(AccountStyle.TooManyAttemptsPage, ct);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rate limit {Policy} rejected a request from client {ClientIp}.")]
    private static partial void LogRejected(ILogger logger, string policy, string clientIp);
}
