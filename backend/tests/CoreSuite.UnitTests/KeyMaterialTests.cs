using System.Security.Cryptography.X509Certificates;
using CoreSuite.Api.Auth;

namespace CoreSuite.UnitTests;

public sealed class KeyMaterialTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"coresuite-keys-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void First_call_creates_a_certificate_with_a_private_key()
    {
        using var certificate = KeyMaterial.LoadOrCreate(_directory, "signing", X509KeyUsageFlags.DigitalSignature);

        Assert.True(certificate.HasPrivateKey);
        Assert.True(File.Exists(Path.Combine(_directory, "signing.pfx")));
        Assert.True(certificate.NotAfter > DateTime.Now.AddYears(9));
    }

    [Fact]
    public void Later_calls_reuse_the_persisted_certificate()
    {
        using var first = KeyMaterial.LoadOrCreate(_directory, "signing", X509KeyUsageFlags.DigitalSignature);
        using var second = KeyMaterial.LoadOrCreate(_directory, "signing", X509KeyUsageFlags.DigitalSignature);

        // Same key after a "restart": tokens issued earlier stay valid.
        Assert.Equal(first.Thumbprint, second.Thumbprint);
    }

    [Fact]
    public void Each_name_gets_its_own_certificate()
    {
        using var signing = KeyMaterial.LoadOrCreate(_directory, "signing", X509KeyUsageFlags.DigitalSignature);
        using var encryption = KeyMaterial.LoadOrCreate(_directory, "encryption", X509KeyUsageFlags.KeyEncipherment);

        Assert.NotEqual(signing.Thumbprint, encryption.Thumbprint);
    }
}
