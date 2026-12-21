using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace CoreSuite.SharedKernel;

/// <summary>
/// The secret in a link sent to a person (candidate submission, H&amp;S, invitation). Only its SHA-256 hash is stored, so a leaked
/// database does not reveal working links; the token itself exists only in the response or email that hands out the link.
/// </summary>
public static class LinkToken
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
