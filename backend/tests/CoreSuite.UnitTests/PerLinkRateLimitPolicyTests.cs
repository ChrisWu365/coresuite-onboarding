using System.Text.RegularExpressions;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.UnitTests;

public class PerLinkRateLimitPolicyTests
{
    [Fact]
    [Trait("AC", "AC-19.7")]
    public void The_limiter_key_of_a_link_is_a_hash_and_never_holds_the_raw_token()
    {
        const string token = "s3cret-portal-token-value";
        var policy = new PerLinkRateLimitPolicy("public-lookup", 30);
        var withToken = new DefaultHttpContext();
        withToken.Request.RouteValues["token"] = token;
        var withoutToken = new DefaultHttpContext();

        var linkKey = policy.GetPartition(withToken).PartitionKey;
        var fallbackKey = policy.GetPartition(withoutToken).PartitionKey;

        Assert.DoesNotContain(token, linkKey, StringComparison.Ordinal);
        Assert.Matches(new Regex("^link:[0-9a-f]{64}$"), linkKey);
        Assert.StartsWith("ip:", fallbackKey, StringComparison.Ordinal);
    }
}
