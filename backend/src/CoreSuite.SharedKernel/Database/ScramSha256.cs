using System.Security.Cryptography;
using System.Text;

namespace CoreSuite.SharedKernel.Database;

/// <summary>
/// A PostgreSQL SCRAM-SHA-256 password verifier (RFC 5802 / 7677), computed here so that <c>ALTER ROLE ... PASSWORD</c> receives the
/// verifier and the password itself never reaches PostgreSQL's statement log. The password is normalised with NFKC first, as Npgsql
/// does before it derives its proof at login (RFC 7613 SASLprep, for the characters a password holds): the raw bytes of a
/// full-width, superscript, decomposed or no-break-space password would give a verifier its owner could never log in with.
/// </summary>
internal static class ScramSha256
{
    // PostgreSQL's own default is 4096. The verifier carries its count and the client follows it, so a stronger one needs no server
    // setting; the client pays it only when it opens a physical connection, which the pool reuses.
    private const int Iterations = 100_000;

    public static string Verifier(string password) => Verifier(password, RandomNumberGenerator.GetBytes(16));

    internal static string Verifier(string password, byte[] salt)
    {
        var salted = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormKC)), salt, Iterations, HashAlgorithmName.SHA256, 32);
        var clientKey = HMACSHA256.HashData(salted, "Client Key"u8);
        var storedKey = SHA256.HashData(clientKey);
        var serverKey = HMACSHA256.HashData(salted, "Server Key"u8);
        return $"SCRAM-SHA-256${Iterations}:{Convert.ToBase64String(salt)}${Convert.ToBase64String(storedKey)}:{Convert.ToBase64String(serverKey)}";
    }
}
