using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Documents;
using Microsoft.AspNetCore.Mvc.Testing;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Each test builds its own host (own limiter state) with small limits; the production defaults are 30 lookups, 10 uploads
/// and 120 step saves / submissions a minute, asserted through the constants the defaults come from.
/// </summary>
[Collection(SharedApiDefinition.Name)]
public class PublicRateLimitTests(ApiFactory factory)
{
    private const int Lookups = 3;

    private const int Uploads = 2;

    private const int Writes = 5;

    private WebApplicationFactory<Program> SmallLimits() => factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("RateLimiting:LookupsPerMinute", Lookups.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:UploadsPerMinute", Uploads.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:WritesPerMinute", Writes.ToString(System.Globalization.CultureInfo.InvariantCulture));
    });

    private static HttpClient ClientFrom(WebApplicationFactory<Program> host, string ip)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ClientAddressFilter.RemoteIpHeader, ip);
        return client;
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    public void The_production_limits_are_30_lookups_10_uploads_and_120_step_saves_a_minute()
    {
        Assert.Equal(30, CoreSuite.SharedKernel.PublicRateLimiting.DefaultLookupsPerMinute);
        Assert.Equal(10, CoreSuite.SharedKernel.PublicRateLimiting.DefaultUploadsPerMinute);
        Assert.Equal(120, CoreSuite.SharedKernel.PublicRateLimiting.DefaultWritesPerMinute);
    }

    [Theory]
    [Trait("AC", "AC-02.38")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("100001")]
    [InlineData("2147483647")]
    public void An_out_of_range_limit_fails_startup_with_a_clear_message(string value)
    {
        using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:LookupsPerMinute", value));

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("RateLimiting:LookupsPerMinute", error.ToString());
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    public async Task Lookups_over_the_limit_get_429_with_retry_after_and_problem_details()
    {
        await using var host = SmallLimits();
        using var client = ClientFrom(host, "198.51.100.10");
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.GetAsync($"{PortalUrl}/unknown-token-{i}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.GetAsync($"{PortalUrl}/unknown-token-x");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        var retryAfter = Assert.Single(limited.Headers.GetValues("Retry-After"));
        Assert.InRange(int.Parse(retryAfter, System.Globalization.CultureInfo.InvariantCulture), 1, 60);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType!.MediaType);
        Assert.Equal(429, (await limited.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetInt32());
    }

    [Fact]
    [Trait("AC", "AC-05.15")]
    public async Task H_and_s_link_lookups_over_the_limit_get_429()
    {
        await using var host = SmallLimits();
        using var client = ClientFrom(host, "198.51.100.30");
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.GetAsync($"/api/public/hs/unknown-token-{i}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.GetAsync("/api/public/hs/unknown-token-x");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-11.9")]
    public async Task Resend_and_summary_calls_share_the_lookup_budget_and_over_the_limit_get_429_without_caching()
    {
        await using var host = SmallLimits();
        using var client = ClientFrom(host, "198.51.100.50");
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.PostAsync($"{PortalUrl}/unknown-token-{i}/resend-link", content: null);
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.PostAsync($"{PortalUrl}/unknown-token-x/resend-link", content: null);
        using var summary = await client.GetAsync($"{PortalUrl}/unknown-token-x/summary");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, summary.StatusCode);
        Assert.True(limited.Headers.CacheControl?.NoStore);
        Assert.Equal("nosniff", Assert.Single(limited.Headers.GetValues("X-Content-Type-Options")));
        Assert.True(limited.Headers.Contains("Retry-After"));
    }

    [Fact]
    [Trait("AC", "AC-10.6")]
    public async Task Step_saves_and_submits_share_the_write_budget_and_over_the_limit_get_429()
    {
        await using var host = SmallLimits();
        using var client = ClientFrom(host, "198.51.100.40");
        for (var i = 0; i < Writes; i++)
        {
            using var step = await PutStepAsync(client, $"unknown-token-{i}", ValidSteps[i % ValidSteps.Length].Route, ValidSteps[i % ValidSteps.Length].Body);
            Assert.Equal(HttpStatusCode.NotFound, step.StatusCode);
        }

        using var limited = await PutStepAsync(client, "unknown-token-x", "identity", ValidIdentity);
        using var submit = await PostSubmitAsync(client, "unknown-token-y");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, submit.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    public async Task The_limit_is_per_client_ip()
    {
        await using var host = SmallLimits();
        using var busy = ClientFrom(host, "198.51.100.20");
        using var other = ClientFrom(host, "198.51.100.21");
        for (var i = 0; i <= Lookups; i++)
        {
            using var _ = await busy.GetAsync($"{PortalUrl}/t{i}");
        }

        using var blocked = await busy.GetAsync($"{PortalUrl}/t-again");
        using var free = await other.GetAsync($"{PortalUrl}/t-again");

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, free.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    public async Task Uploads_over_the_limit_get_429_while_lookups_have_their_own_budget()
    {
        await using var host = SmallLimits();
        using var client = ClientFrom(host, "198.51.100.30");
        for (var i = 0; i < Uploads; i++)
        {
            using var allowed = await PostUploadAsync(client, "unknown-token", Pdf(), DocumentTypeIds.Other);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
        }

        using var limited = await PostUploadAsync(client, "unknown-token", Pdf(), DocumentTypeIds.Other);
        using var lookup = await client.GetAsync($"{PortalUrl}/unknown-token");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    public async Task Step_saves_and_submissions_share_a_larger_budget_of_their_own()
    {
        await using var host = SmallLimits();
        using var client = ClientFrom(host, "198.51.100.50");
        // More writes than the lookup limit (3) pass, so a wizard walk by several workers behind one address is not cut off.
        var statuses = new List<HttpStatusCode>();
        foreach (var (route, body) in ValidSteps.Take(4))
        {
            using var step = await PutStepAsync(client, "unknown-token", route, body);
            statuses.Add(step.StatusCode);
        }

        using var submit = await PostSubmitAsync(client, "unknown-token");
        statuses.Add(submit.StatusCode);
        using var limited = await PutStepAsync(client, "unknown-token", "health", ValidHealth);
        // Lookups and uploads were not touched by the writes: their own budgets are still whole.
        using var lookup = await client.GetAsync($"{PortalUrl}/unknown-token");
        using var upload = await PostUploadAsync(client, "unknown-token", Pdf(), DocumentTypeIds.Other);

        Assert.Equal(Enumerable.Repeat(HttpStatusCode.NotFound, Writes), statuses);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    public async Task Lookups_keep_their_own_limit_when_the_writes_budget_is_larger()
    {
        await using var host = SmallLimits();
        using var client = ClientFrom(host, "198.51.100.51");
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.GetAsync($"{PortalUrl}/unknown-token");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.GetAsync($"{PortalUrl}/unknown-token");
        using var write = await PutStepAsync(client, "unknown-token", "health", ValidHealth);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, write.StatusCode);
    }

    // In-journey reads of a valid link (one candidate makes dozens during the induction) use the write budget, so a site's
    // shared Wi-Fi is not locked out by the 30-a-minute lookup limit. One host for all routes: every extra host adds an
    // EF service provider, and more than twenty in the test process trips ManyServiceProvidersCreatedWarning.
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
    public async Task In_journey_reads_use_the_write_budget_while_the_entry_lookup_keeps_the_lookup_budget()
    {
        await using var host = SmallLimits();
        for (var r = 0; r < InJourneyReads.Length; r++)
        {
            var route = InJourneyReads[r];
            using var client = ClientFrom(host, $"198.51.100.{60 + r}");
            for (var i = 0; i < Writes; i++)
            {
                using var response = await client.GetAsync($"{PortalUrl}/unknown-token/{route}");
                Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{route}: request {i + 1} of {Writes} got {response.StatusCode}, expected 404 (write budget)");
            }

            using var limited = await client.GetAsync($"{PortalUrl}/unknown-token/{route}");
            Assert.True(limited.StatusCode == HttpStatusCode.TooManyRequests, $"{route}: request {Writes + 1} got {limited.StatusCode}, expected 429");
        }

        using var entryClient = ClientFrom(host, "198.51.100.70");
        for (var i = 0; i < Lookups; i++)
        {
            using var read = await entryClient.GetAsync($"{PortalUrl}/unknown-token/induction");
            Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        }

        var entry = new List<HttpStatusCode>();
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await entryClient.GetAsync($"{PortalUrl}/unknown-token");
            entry.Add(allowed.StatusCode);
        }

        using var entryLimited = await entryClient.GetAsync($"{PortalUrl}/unknown-token");

        Assert.Equal(Enumerable.Repeat(HttpStatusCode.NotFound, Lookups), entry);
        Assert.Equal(HttpStatusCode.TooManyRequests, entryLimited.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    public async Task Admin_endpoints_are_not_limited()
    {
        await using var host = SmallLimits();
        using var browser = host.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        admin.DefaultRequestHeaders.Add(ClientAddressFilter.RemoteIpHeader, "198.51.100.40");

        for (var i = 0; i < Lookups + Uploads + 5; i++)
        {
            using var response = await admin.GetAsync("/api/admin/candidates");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}
