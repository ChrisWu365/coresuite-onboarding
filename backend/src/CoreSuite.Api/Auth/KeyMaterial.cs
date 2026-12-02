using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace CoreSuite.Api.Auth;

/// <summary>
/// Self-signed certificates for token signing and encryption, generated on first boot and reused afterwards
/// so tokens issued before a restart or redeploy stay valid.
/// </summary>
public static class KeyMaterial
{
    // No rotation is implemented; the validity is long enough that expiry is not an operational concern.
    private static readonly TimeSpan Validity = TimeSpan.FromDays(3650);

    public static X509Certificate2 LoadOrCreate(string directory, string name, X509KeyUsageFlags usage)
    {
        var path = Path.Combine(directory, $"{name}.pfx");
        if (File.Exists(path))
        {
            return X509CertificateLoader.LoadPkcs12FromFile(path, password: null);
        }

        Directory.CreateDirectory(directory);
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN=CoreSuite {name}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(usage, critical: true));

        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(now.AddMinutes(-5), now.Add(Validity));
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            // The file holds a private key: created readable by the application user only, never wider.
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using (var file = new FileStream(path, options))
        {
            file.Write(certificate.Export(X509ContentType.Pfx));
        }

        return X509CertificateLoader.LoadPkcs12FromFile(path, password: null);
    }
}
