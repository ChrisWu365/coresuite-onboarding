using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using IPNetwork = System.Net.IPNetwork;

namespace CoreSuite.IntegrationTests;

/// <summary>Forwarded headers change the client address and scheme only when they come from a trusted proxy.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-01.39")]
public class ForwardedHeadersTests(ApiFactory factory)
{
    private static async Task<SeenClient> SendAsync(
        WebApplicationFactory<Program> host, ClientAddressFilter probe, string remoteIp, string forwardedFor, string proto = "https")
    {
        var id = Guid.NewGuid().ToString("N");
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Add(ClientAddressFilter.RemoteIpHeader, remoteIp);
        request.Headers.Add(ClientAddressFilter.IdHeader, id);
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add("X-Forwarded-Proto", proto);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return probe.Seen[id];
    }

    [Fact]
    public async Task Headers_from_an_untrusted_source_are_ignored()
    {
        var seen = await SendAsync(factory, factory.ClientAddress, "203.0.113.9", "198.51.100.7");

        Assert.Equal(IPAddress.Parse("203.0.113.9"), seen.RemoteIp);
        Assert.Equal("http", seen.Scheme);
    }

    [Fact]
    public async Task Headers_from_the_loopback_proxy_are_applied()
    {
        var seen = await SendAsync(factory, factory.ClientAddress, "127.0.0.1", "198.51.100.7");

        Assert.Equal(IPAddress.Parse("198.51.100.7"), seen.RemoteIp);
        Assert.Equal("https", seen.Scheme);
    }

    [Fact]
    public async Task Only_the_address_the_proxy_appended_counts_so_a_spoofed_one_is_ignored()
    {
        var seen = await SendAsync(factory, factory.ClientAddress, "127.0.0.1", "6.6.6.6, 198.51.100.7");

        Assert.Equal(IPAddress.Parse("198.51.100.7"), seen.RemoteIp);
    }

    [Fact]
    public async Task A_configured_trusted_network_is_honoured_and_others_still_are_not()
    {
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.PostConfigure<ForwardedHeadersOptions>(options => options.KnownIPNetworks.Add(IPNetwork.Parse("10.1.0.0/16")))));

        var inside = await SendAsync(host, factory.ClientAddress, "10.1.2.3", "198.51.100.7");
        var outside = await SendAsync(host, factory.ClientAddress, "10.2.0.1", "198.51.100.7");

        Assert.Equal(IPAddress.Parse("198.51.100.7"), inside.RemoteIp);
        Assert.Equal("https", inside.Scheme);
        Assert.Equal(IPAddress.Parse("10.2.0.1"), outside.RemoteIp);
        Assert.Equal("http", outside.Scheme);
    }

    [Fact]
    public async Task Trusting_the_container_network_is_off_unless_configured()
    {
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureServices(_ => { }));
        var options = host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ForwardedHeadersOptions>>().Value;

        Assert.All(options.KnownIPNetworks, network => Assert.True(IPAddress.IsLoopback(network.BaseAddress)));
        Assert.Equal(1, options.ForwardLimit);
    }
}
