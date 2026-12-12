using System.Net;
using CoreSuite.Modules.Hr.Documents;
using Microsoft.Extensions.Logging;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

// What a refusal looks like and logs (AC-19.6, AC-19.7).
public partial class PublicRateLimitTests
{
    private static readonly bool[] ExpectedRefusals = [false, false, true, false, true];

    [Fact]
    [Trait("AC", "AC-19.6")]
    public async Task An_ip_cap_refusal_keeps_problem_details_retry_after_no_store_and_nosniff()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        for (var i = 0; i < IpLookups; i++)
        {
            using var allowed = await client.GetAsync($"{PortalUrl}/{NewToken()}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.GetAsync($"{PortalUrl}/{NewToken()}");

        await AssertRefusedAsync(limited);
    }

    [Fact]
    [Trait("AC", "AC-19.7")]
    public async Task Each_refusal_logs_once_with_the_policy_that_refused_it_and_no_entry_holds_a_token()
    {
        const string ip = "198.51.100.99";
        using var client = ClientFrom(SmallLimits(), ip);
        var spent = NewToken();
        var second = NewToken();
        var third = NewToken();
        string[] allTokens = [spent, second, third];
        using var capture = factory.Logs.Start();

        // Two uploads pass, the third is the link limit (3 of the IP cap's 4), the fourth passes, the fifth is the IP cap.
        var statuses = new List<HttpStatusCode>();
        foreach (var token in new[] { spent, spent, spent, second, third })
        {
            using var response = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.Other);
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(ExpectedRefusals, statuses.Select(status => status == HttpStatusCode.TooManyRequests));
        var refusals = factory.Logs.Entries.Where(entry => entry.Level == LogLevel.Warning && entry.Values.ContainsKey("Policy")).ToList();
        Assert.Equal(2, refusals.Count);
        Assert.Equal("public-upload", refusals[0].Values["Policy"]);
        Assert.Equal("public-upload-ip", refusals[1].Values["Policy"]);
        Assert.All(refusals, entry =>
        {
            Assert.Equal("api/public/candidates/{token}/documents", entry.Values["Route"]);
            Assert.Equal(ip, entry.Values["ClientIp"]);
        });
        foreach (var token in allTokens)
        {
            Assert.DoesNotContain(factory.Logs.Entries, entry => entry.AllText.Contains(token, StringComparison.Ordinal));
        }
    }
}
