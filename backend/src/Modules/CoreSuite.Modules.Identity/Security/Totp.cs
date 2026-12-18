using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// RFC 6238 time-based one-time passwords: HMAC-SHA1, 6 digits, 30 seconds. SHA-1 is not a choice: it is the one algorithm every
/// authenticator app implements, and an HMAC does not depend on the collision resistance that broke SHA-1 as a plain hash.
/// </summary>
public static class Totp
{
    public const int StepSeconds = 30;

    public const int Digits = 6;

    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    /// <summary>How many steps before and after the current one still count: the phone's clock and the typing take a moment (AC-38.5).</summary>
    private const int Window = 1;

    public static long StepOf(DateTimeOffset time) => Math.DivRem(time.ToUnixTimeSeconds(), StepSeconds, out _);

    [SuppressMessage("Security", "CA5350:Do Not Use Weak Cryptographic Algorithms", Justification = "RFC 6238 and every authenticator app require HMAC-SHA1; an HMAC does not rely on SHA-1's broken collision resistance. Approved by the human at slice 32 Gate 2.")]
    public static string Code(ReadOnlySpan<byte> key, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
        HMACSHA1.HashData(key, counter, hash);

        // Dynamic truncation, RFC 4226 section 5.3.
        var offset = hash[^1] & 0x0F;
        var binary = BinaryPrimitives.ReadInt32BigEndian(hash.Slice(offset, 4)) & 0x7FFFFFFF;
        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>The bytes of an RFC 4648 base32 key (capital letters and 2-7, as Identity writes them), or <c>null</c> when it is not one.</summary>
    public static byte[]? DecodeBase32(string value)
    {
        if (value.Length == 0)
        {
            return null;
        }

        var bytes = new List<byte>(value.Length * 5 / 8);
        var buffer = 0;
        var bits = 0;
        foreach (var letter in value)
        {
            var index = Base32Alphabet.IndexOf(letter, StringComparison.Ordinal);
            if (index < 0)
            {
                return null;
            }

            buffer = (buffer << 5) | index;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(buffer >> bits));
                buffer &= (1 << bits) - 1;
            }
        }

        return [.. bytes];
    }

    /// <summary>
    /// The step the code belongs to when it is one of the steps around <paramref name="now"/>; <c>null</c> for anything else, including a
    /// code that is not six digits. All three steps are always compared, so the time taken does not say which one matched.
    /// </summary>
    public static long? FindStep(string base32Key, string code, DateTimeOffset now)
    {
        var key = DecodeBase32(base32Key);
        var typed = code.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        if (key is null || typed.Length != Digits || !typed.All(char.IsAsciiDigit))
        {
            return null;
        }

        var current = StepOf(now);
        long? found = null;
        for (var step = current - Window; step <= current + Window; step++)
        {
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(key, step)), Encoding.ASCII.GetBytes(typed)))
            {
                found = step;
            }
        }

        return found;
    }
}
