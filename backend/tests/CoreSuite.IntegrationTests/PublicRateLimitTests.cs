using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Documents;
using Microsoft.AspNetCore.Mvc.Testing;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Each test builds its own host (own limiter state) with small limits; the production defaults are 30 and 10
/// and are asserted through the constants the defaults come from.
/// </summary>
[Collection(SharedApiDefinition.Name)]
public class PublicRateLimitTests(ApiFactory factory)
{
    private const int Lookups = 3;

    private const int Uploads = 2;

    private WebApplicationFactory<Program> SmallLimits() => factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("RateLimiting:LookupsPerMinute", Lookups.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:UploadsPerMinute", Uploads.ToString(System.Globalization.CultureInfo.InvariantCulture));
    });

    private static HttpClient ClientFrom(WebApplicationFactory<Program> host, string ip)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ClientAddressFilter.RemoteIpHeader, ip);
        return client;
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    public void The_production_limits_are_30_lookups_and_10_uploads_a_minute()
    {
        Assert.Equal(30, CoreSuite.SharedKernel.PublicRateLimiting.DefaultLookupsPerMinute);
        Assert.Equal(10, CoreSuite.SharedKernel.PublicRateLimiting.DefaultUploadsPerMinute);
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
