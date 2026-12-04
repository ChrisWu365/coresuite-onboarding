using System.Net;
using CoreSuite.Api.Auth;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-01.39")]
public class ForwardedHeadersSetupTests
{
    [Fact]
    public void The_subnet_of_each_interface_address_is_trusted_with_its_host_bits_cleared()
    {
        var networks = ForwardedHeadersSetup.ContainerNetworks(
        [
            (IPAddress.Parse("172.18.0.5"), 16),
            (IPAddress.Parse("10.20.30.77"), 20),
            (IPAddress.Parse("fd00:1234:5678:9abc::7"), 64),
        ]).Select(network => network.ToString()).ToList();

        Assert.Equal(["172.18.0.0/16", "10.20.16.0/20", "fd00:1234:5678:9abc::/64"], networks);
    }

    [Fact]
    public void Loopback_link_local_and_duplicate_addresses_add_nothing()
    {
        var networks = ForwardedHeadersSetup.ContainerNetworks(
        [
            (IPAddress.Loopback, 8),
            (IPAddress.IPv6Loopback, 128),
            (IPAddress.Parse("fe80::1"), 64),
            (IPAddress.Parse("172.18.0.5"), 16),
            (IPAddress.Parse("172.18.0.9"), 16),
        ]).Select(network => network.ToString()).ToList();

        Assert.Equal(["172.18.0.0/16"], networks);
    }
}
