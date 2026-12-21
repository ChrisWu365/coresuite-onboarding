using System.Threading.RateLimiting;
using CoreSuite.SharedKernel;

namespace CoreSuite.Api.Auth;

/// <summary>
/// The per-link limit of the invitation page (AC-33.14): at most <see cref="DefaultPerMinute"/> POSTs a minute for one token,
/// whatever address they come from, so a guessed token cannot be tried from many addresses. The endpoint's own limiter policy
/// already limits the address, and an endpoint can carry only one, so the page asks this limiter itself. It keys on the token's
/// hash, so the token is not kept in memory beyond the request.
/// </summary>
public sealed class InvitationLinkLimiter : IDisposable
{
    public const int DefaultPerMinute = 10;

    private readonly PartitionedRateLimiter<string> _limiter;

    public InvitationLinkLimiter(int permitsPerMinute) => _limiter = PartitionedRateLimiter.Create<string, string>(hash =>
        RateLimitPartition.GetFixedWindowLimiter(hash, _ => new FixedWindowRateLimiterOptions { PermitLimit = permitsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    /// <summary>True when this POST for the token is within the limit; it counts as one attempt.</summary>
    public bool TryAcquire(string? token)
    {
        using var lease = _limiter.AttemptAcquire(string.IsNullOrWhiteSpace(token) ? string.Empty : LinkToken.Hash(token));
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
