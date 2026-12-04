using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace CoreSuite.Api.Auth;

/// <summary>
/// Trusts X-Forwarded-* only from the reverse proxy. By default that is loopback (the ASP.NET default). In Docker
/// Compose the proxy (Caddy) is another container on the api's network and its address is not known in advance,
/// and a fixed subnet would collide when the same file runs as a second project; with
/// <c>ForwardedHeaders:TrustContainerNetwork</c> the subnets of the container's own network interfaces are
/// trusted instead. Nothing outside those networks can set the client address, scheme or host.
/// </summary>
public static class ForwardedHeadersSetup
{
    public const string TrustContainerNetworkKey = "ForwardedHeaders:TrustContainerNetwork";

    public static void AddCoreSuiteForwardedHeaders(this WebApplicationBuilder builder)
    {
        var trustContainerNetwork = builder.Configuration.GetValue<bool>(TrustContainerNetworkKey);
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            // X-Forwarded-For is the client address the rate limiter partitions by; Proto and Host keep the
            // OpenIddict issuer and redirect URIs on https://<DOMAIN> behind Caddy.
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            options.ForwardLimit = 1;

            if (trustContainerNetwork)
            {
                foreach (var network in ContainerNetworks(CurrentInterfaceAddresses()))
                {
                    options.KnownIPNetworks.Add(network);
                }
            }
        });
    }

    /// <summary>The subnet of every non-loopback, non-link-local interface address.</summary>
    public static IEnumerable<IPNetwork> ContainerNetworks(IEnumerable<(IPAddress Address, int PrefixLength)> addresses) => addresses
        .Where(entry => !IPAddress.IsLoopback(entry.Address) && !entry.Address.IsIPv6LinkLocal && entry.PrefixLength > 0)
        .Select(entry => new IPNetwork(Mask(entry.Address, entry.PrefixLength), entry.PrefixLength))
        .Distinct();

    private static IEnumerable<(IPAddress, int)> CurrentInterfaceAddresses() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(nic => nic.OperationalStatus == OperationalStatus.Up && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(nic => nic.GetIPProperties().UnicastAddresses)
        .Where(info => info.Address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6)
        .Select(info => (info.Address, info.PrefixLength));

    // IPNetwork requires the host bits of its base address to be zero.
    private static IPAddress Mask(IPAddress address, int prefixLength)
    {
        var bytes = address.GetAddressBytes();
        for (var i = 0; i < bytes.Length; i++)
        {
            var bits = Math.Clamp(prefixLength - (i * 8), 0, 8);
            bytes[i] &= (byte)(0xFF << (8 - bits));
        }

        return new IPAddress(bytes);
    }
}
