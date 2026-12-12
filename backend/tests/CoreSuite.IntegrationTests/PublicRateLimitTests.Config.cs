using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

// Startup validation of the limits and the structural link-key rule.
public partial class PublicRateLimitTests
{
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

    [Theory]
    [Trait("AC", "AC-19.8")]
    [InlineData("RateLimiting:IpLookupsPerMinute", "0")]
    [InlineData("RateLimiting:IpUploadsPerMinute", "abc")]
    [InlineData("RateLimiting:IpWritesPerMinute", "100001")]
    public void An_out_of_range_ip_cap_fails_startup_naming_the_key(string key, string value)
    {
        using var host = factory.WithWebHostBuilder(builder => builder.UseSetting(key, value));

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains(key, error.ToString());
    }

    [Theory]
    [Trait("AC", "AC-19.8")]
    [InlineData("RateLimiting:LookupsPerMinute", "RateLimiting:IpLookupsPerMinute")]
    [InlineData("RateLimiting:UploadsPerMinute", "RateLimiting:IpUploadsPerMinute")]
    [InlineData("RateLimiting:WritesPerMinute", "RateLimiting:IpWritesPerMinute")]
    public void An_ip_cap_below_its_per_link_limit_fails_startup_naming_the_ip_key(string linkKey, string ipKey)
    {
        using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting(linkKey, "50");
            builder.UseSetting(ipKey, "49");
        });

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains(ipKey, error.ToString());
    }

    [Fact]
    [Trait("AC", "AC-19.8")]
    public void An_ip_cap_equal_to_its_per_link_limit_is_accepted()
    {
        using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:LookupsPerMinute", "50");
            builder.UseSetting("RateLimiting:IpLookupsPerMinute", "50");
        });

        var startupError = Record.Exception(() => host.CreateClient().Dispose());

        Assert.Null(startupError);
    }

    // The per-link policies partition by the "token" route value; an endpoint without one would silently fall back to the
    // IP key and lose the per-link budget, so a new public route without {token} must fail here.
    [Fact]
    [Trait("AC", "AC-19.1")]
    [Trait("AC", "AC-19.3")]
    public void Every_endpoint_with_a_public_policy_has_a_token_route_parameter()
    {
        string[] policies =
        [
            CoreSuite.SharedKernel.PublicRateLimiting.LookupPolicy,
            CoreSuite.SharedKernel.PublicRateLimiting.UploadPolicy,
            CoreSuite.SharedKernel.PublicRateLimiting.WritePolicy,
        ];
        var endpoints = SmallLimits().Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => policies.Contains(endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName))
            .ToList();

        Assert.NotEmpty(endpoints);
        Assert.All(endpoints, endpoint => Assert.Contains(endpoint.RoutePattern.Parameters, parameter => parameter.Name == "token"));
    }
}
