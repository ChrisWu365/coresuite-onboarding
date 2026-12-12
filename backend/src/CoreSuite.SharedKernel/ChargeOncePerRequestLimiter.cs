using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Makes the per-IP limiter charge a request at most once. The rate limiting middleware tries a request twice when the
/// endpoint limiter refuses it (a non-waiting acquire of the global and endpoint limiters, then a waiting acquire of both),
/// and a fixed-window permit is not given back, so a request refused by its link would otherwise cost two IP permits.
/// A request that already holds an IP permit gets a free one on the second try; a request the IP cap refused records
/// nothing and is refused again.
/// </summary>
internal sealed class ChargeOncePerRequestLimiter(PartitionedRateLimiter<HttpContext> inner) : PartitionedRateLimiter<HttpContext>
{
    private static readonly object PaidKey = new();

    public override RateLimiterStatistics? GetStatistics(HttpContext resource) => inner.GetStatistics(resource);

    protected override RateLimitLease AttemptAcquireCore(HttpContext resource, int permitCount) =>
        AlreadyPaid(resource) ? FreeLease.Instance : Remember(resource, inner.AttemptAcquire(resource, permitCount));

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(HttpContext resource, int permitCount, CancellationToken cancellationToken) =>
        AlreadyPaid(resource) ? FreeLease.Instance : Remember(resource, await inner.AcquireAsync(resource, permitCount, cancellationToken));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }

    private static bool AlreadyPaid(HttpContext resource) => resource.Items.ContainsKey(PaidKey);

    private static RateLimitLease Remember(HttpContext resource, RateLimitLease lease)
    {
        if (lease.IsAcquired)
        {
            resource.Items[PaidKey] = true;
        }

        return lease;
    }

    private sealed class FreeLease : RateLimitLease
    {
        public static readonly FreeLease Instance = new();

        public override bool IsAcquired => true;

        public override IEnumerable<string> MetadataNames => [];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = null;
            return false;
        }
    }
}
