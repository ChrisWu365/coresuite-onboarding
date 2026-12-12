using System.Net;
using CoreSuite.Modules.Hr.Documents;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

// Per-link budgets: the three policies stay separate from each other (AC-19.3).
public partial class PublicRateLimitTests
{
    [Fact]
    [Trait("AC", "AC-02.38")]
    [Trait("AC", "AC-19.3")]
    public async Task Uploads_over_the_limit_get_429_while_lookups_have_their_own_budget()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        var token = NewToken();
        for (var i = 0; i < Uploads; i++)
        {
            using var allowed = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.Other);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
        }

        using var limited = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.Other);
        using var lookup = await client.GetAsync($"{PortalUrl}/{token}");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    [Trait("AC", "AC-19.3")]
    public async Task Step_saves_and_submissions_share_a_larger_budget_of_their_own()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        var token = NewToken();
        // More writes than the lookup limit (3) pass, so a wizard walk by several workers behind one address is not cut off.
        var statuses = new List<HttpStatusCode>();
        foreach (var (route, body) in ValidSteps.Take(4))
        {
            using var step = await PutStepAsync(client, token, route, body);
            statuses.Add(step.StatusCode);
        }

        using var submit = await PostSubmitAsync(client, token);
        statuses.Add(submit.StatusCode);
        using var limited = await PutStepAsync(client, token, "health", ValidHealth);
        // Lookups and uploads were not touched by the writes: their own budgets are still whole.
        using var lookup = await client.GetAsync($"{PortalUrl}/{token}");
        using var upload = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.Other);

        Assert.Equal(Enumerable.Repeat(HttpStatusCode.NotFound, Writes), statuses);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    [Trait("AC", "AC-19.3")]
    public async Task Lookups_keep_their_own_limit_when_the_writes_budget_is_larger()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        var token = NewToken();
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.GetAsync($"{PortalUrl}/{token}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.GetAsync($"{PortalUrl}/{token}");
        using var write = await PutStepAsync(client, token, "health", ValidHealth);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, write.StatusCode);
    }

    // In-journey reads of a valid link (one candidate makes dozens during the induction) use the write budget, so a site's
    // shared Wi-Fi is not locked out by the 30-a-minute lookup limit.
    private static readonly string[] InJourneyReads =
    [
        "agreement",
        "agreement/pdf",
        "agreement/signed",
        "induction",
        "induction/3f2c1a9e-7b5d-4c8a-9e1f-0a2b3c4d5e6f/pdf",
        "hs-acknowledgement/signed",
    ];

    [Fact]
    [Trait("AC", "AC-02.38")]
    [Trait("AC", "AC-19.3")]
    public async Task In_journey_reads_use_the_write_budget_while_the_entry_lookup_keeps_the_lookup_budget()
    {
        var host = SmallLimits();
        foreach (var route in InJourneyReads)
        {
            using var client = ClientFrom(host, NewIp());
            var token = NewToken();
            for (var i = 0; i < Writes; i++)
            {
                using var response = await client.GetAsync($"{PortalUrl}/{token}/{route}");
                Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{route}: request {i + 1} of {Writes} got {response.StatusCode}, expected 404 (write budget)");
            }

            using var limited = await client.GetAsync($"{PortalUrl}/{token}/{route}");
            Assert.True(limited.StatusCode == HttpStatusCode.TooManyRequests, $"{route}: request {Writes + 1} got {limited.StatusCode}, expected 429");
        }

        using var entryClient = ClientFrom(host, NewIp());
        var entryToken = NewToken();
        for (var i = 0; i < Lookups; i++)
        {
            using var read = await entryClient.GetAsync($"{PortalUrl}/{entryToken}/induction");
            Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        }

        var entry = new List<HttpStatusCode>();
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await entryClient.GetAsync($"{PortalUrl}/{entryToken}");
            entry.Add(allowed.StatusCode);
        }

        using var entryLimited = await entryClient.GetAsync($"{PortalUrl}/{entryToken}");

        Assert.Equal(Enumerable.Repeat(HttpStatusCode.NotFound, Lookups), entry);
        Assert.Equal(HttpStatusCode.TooManyRequests, entryLimited.StatusCode);
    }
}
