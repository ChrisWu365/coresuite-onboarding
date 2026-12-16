using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The public limits are per link (Slice 19) with a per-IP cap on top. One host with small limits serves most tests (every
/// extra host adds an EF service provider, and more than twenty in the test process fail with
/// <c>ManyServiceProvidersCreatedWarning</c>). Partitions are per link and per IP, so each test uses its own tokens and
/// addresses. The production defaults are 30 lookups, 10 uploads and 120 step saves / submissions a minute per link and
/// 300 / 100 / 1,200 a minute per IP, asserted through the constants the defaults come from.
/// </summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public partial class PublicRateLimitTests(ApiFactory factory)
{
    private const int Lookups = 3;

    private const int Uploads = 2;

    private const int Writes = 5;

    private const int IpLookups = 6;

    private const int IpUploads = 4;

    private const int IpWrites = 10;

    private static readonly object HostGate = new();

    private static WebApplicationFactory<Program>? _small;

    private static int _nextAddress;

    // Disposed with the factory, which disposes every host derived from it.
    private WebApplicationFactory<Program> SmallLimits()
    {
        lock (HostGate)
        {
            return _small ??= factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("RateLimiting:LookupsPerMinute", Lookups.ToString(CultureInfo.InvariantCulture));
                builder.UseSetting("RateLimiting:UploadsPerMinute", Uploads.ToString(CultureInfo.InvariantCulture));
                builder.UseSetting("RateLimiting:WritesPerMinute", Writes.ToString(CultureInfo.InvariantCulture));
                builder.UseSetting("RateLimiting:IpLookupsPerMinute", IpLookups.ToString(CultureInfo.InvariantCulture));
                builder.UseSetting("RateLimiting:IpUploadsPerMinute", IpUploads.ToString(CultureInfo.InvariantCulture));
                builder.UseSetting("RateLimiting:IpWritesPerMinute", IpWrites.ToString(CultureInfo.InvariantCulture));
            });
        }
    }

    private static string NewIp() => $"203.0.113.{Interlocked.Increment(ref _nextAddress)}";

    private static string NewToken() => $"link-{Guid.NewGuid():N}";

    private static HttpClient ClientFrom(WebApplicationFactory<Program> host, string ip)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ClientAddressFilter.RemoteIpHeader, ip);
        return client;
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage limited)
    {
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        var retryAfter = Assert.Single(limited.Headers.GetValues("Retry-After"));
        Assert.InRange(int.Parse(retryAfter, CultureInfo.InvariantCulture), 1, 60);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType!.MediaType);
        Assert.Equal(429, (await limited.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetInt32());
        Assert.True(limited.Headers.CacheControl?.NoStore);
        Assert.Equal("nosniff", Assert.Single(limited.Headers.GetValues("X-Content-Type-Options")));
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    [Trait("AC", "AC-19.4")]
    public void The_production_limits_are_30_lookups_10_uploads_and_120_step_saves_a_minute_per_link_and_ten_times_that_per_ip()
    {
        Assert.Equal(30, CoreSuite.SharedKernel.PublicRateLimiting.DefaultLookupsPerMinute);
        Assert.Equal(10, CoreSuite.SharedKernel.PublicRateLimiting.DefaultUploadsPerMinute);
        Assert.Equal(120, CoreSuite.SharedKernel.PublicRateLimiting.DefaultWritesPerMinute);
        Assert.Equal(300, CoreSuite.SharedKernel.PublicRateLimiting.DefaultIpLookupsPerMinute);
        Assert.Equal(100, CoreSuite.SharedKernel.PublicRateLimiting.DefaultIpUploadsPerMinute);
        Assert.Equal(1200, CoreSuite.SharedKernel.PublicRateLimiting.DefaultIpWritesPerMinute);
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    [Trait("AC", "AC-19.2")]
    [Trait("AC", "AC-19.6")]
    public async Task Lookups_over_the_limit_of_one_link_get_429_with_retry_after_and_problem_details()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        var token = NewToken();
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.GetAsync($"{PortalUrl}/{token}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.GetAsync($"{PortalUrl}/{token}");

        await AssertRefusedAsync(limited);
    }

    [Fact]
    [Trait("AC", "AC-05.15")]
    [Trait("AC", "AC-19.2")]
    public async Task H_and_s_link_lookups_over_the_limit_get_429()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        var token = NewToken();
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.GetAsync($"/api/public/hs/{token}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.GetAsync($"/api/public/hs/{token}");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-11.9")]
    [Trait("AC", "AC-19.2")]
    public async Task Resend_and_summary_calls_share_the_lookup_budget_and_over_the_limit_get_429_without_caching()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        var token = NewToken();
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.PostAsync($"{PortalUrl}/{token}/resend-link", content: null);
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.PostAsync($"{PortalUrl}/{token}/resend-link", content: null);
        using var summary = await client.GetAsync($"{PortalUrl}/{token}/summary");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, summary.StatusCode);
        Assert.True(limited.Headers.CacheControl?.NoStore);
        Assert.Equal("nosniff", Assert.Single(limited.Headers.GetValues("X-Content-Type-Options")));
        Assert.True(limited.Headers.Contains("Retry-After"));
    }

    [Fact]
    [Trait("AC", "AC-10.6")]
    [Trait("AC", "AC-19.2")]
    public async Task Step_saves_and_submits_share_the_write_budget_and_over_the_limit_get_429()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        var token = NewToken();
        for (var i = 0; i < Writes; i++)
        {
            using var step = await PutStepAsync(client, token, ValidSteps[i % ValidSteps.Length].Route, ValidSteps[i % ValidSteps.Length].Body);
            Assert.Equal(HttpStatusCode.NotFound, step.StatusCode);
        }

        using var limited = await PutStepAsync(client, token, "identity", ValidIdentity);
        using var submit = await PostSubmitAsync(client, token);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, submit.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    [Trait("AC", "AC-19.9")]
    public async Task Admin_endpoints_are_not_limited()
    {
        var host = SmallLimits();
        using var browser = host.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);
        using var admin = ClientFrom(host, NewIp());
        admin.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        admin.DefaultRequestHeaders.Add(CoreSuite.SharedKernel.TenantAccessAttribute.HeaderName, CoreSuite.SharedKernel.DefaultTenant.Id);

        // More than every per-link and per-IP cap of this host.
        for (var i = 0; i < IpWrites + IpLookups + IpUploads; i++)
        {
            using var response = await admin.GetAsync("/api/admin/candidates");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}
