using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.SharedKernel;

/// <summary>
/// One public policy, counted per link: the partition key is a SHA-256 hash of the <c>token</c> route value, so the secret
/// never sits in memory as a limiter key. An endpoint without a token falls back to the client IP. The policy writes its own
/// 429 so the log names it (the per-IP cap in <see cref="PublicRateLimiting"/> logs <c>{policy}-ip</c>).
/// </summary>
internal sealed class PerLinkRateLimitPolicy(string name, int permitLimit) : IRateLimiterPolicy<string>
{
    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected { get; } =
        (rejected, _) => PublicRateLimiting.WriteRejectionAsync(rejected, name);

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(
            PartitionKey(httpContext),
            _ => PublicRateLimiting.PerMinute(permitLimit));

    // The prefixes keep a link key and an address key from ever being equal.
    private static string PartitionKey(HttpContext context)
    {
        var token = context.Request.RouteValues["token"]?.ToString();
        return string.IsNullOrEmpty(token)
            ? $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}"
            : $"link:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)))}";
    }
}
