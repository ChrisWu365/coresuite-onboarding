using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// The secret in a submission link. Only its SHA-256 hash is stored, so a leaked database does not reveal
/// working links; the token itself exists only in the response that hands out the link.
/// </summary>
public static class CandidateToken
{
    public const int SizeBytes = 32;

    public const int HashLength = 64;

    public static string Generate() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SizeBytes));

    /// <summary>Lower-case hex SHA-256 of the token exactly as it appears in the link.</summary>
    public static string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
