using System.Security.Cryptography;
using System.Text;

namespace CoreSuite.SharedKernel;

/// <summary>
/// AES-256-GCM field encryption. A protected value is <c>base64(nonce | ciphertext | tag)</c>; the nonce is
/// random per call, so equal plain texts never produce equal ciphertexts, and the tag makes tampering detectable.
/// </summary>
public sealed class AesGcmFieldProtector : IFieldProtector
{
    public const int KeySizeBytes = 32;

    private const int NonceSizeBytes = 12;

    private const int TagSizeBytes = 16;

    private readonly byte[] _key;

    public AesGcmFieldProtector(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != KeySizeBytes)
        {
            throw new ArgumentException($"The data encryption key must be exactly {KeySizeBytes} bytes.", nameof(key));
        }

        _key = [.. key];
    }

    /// <summary>
    /// Builds the protector from the <c>App:DataEncryptionKey</c> setting. A missing or malformed key stops the
    /// application at startup: running without it would either store personal data unencrypted or fail later.
    /// </summary>
    public static AesGcmFieldProtector FromBase64Key(string? base64Key)
    {
        const string Hint = "App:DataEncryptionKey (env App__DataEncryptionKey) must be a base64-encoded 32-byte key.";
        if (string.IsNullOrWhiteSpace(base64Key))
        {
            throw new InvalidOperationException($"The data encryption key is missing. {Hint}");
        }

        var key = new byte[KeySizeBytes + 1];
        if (!Convert.TryFromBase64String(base64Key.Trim(), key, out var written) || written != KeySizeBytes)
        {
            throw new InvalidOperationException($"The data encryption key is not valid. {Hint}");
        }

        return new AesGcmFieldProtector(key[..KeySizeBytes]);
    }

    public string Protect(string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var output = new byte[NonceSizeBytes + plainBytes.Length + TagSizeBytes];
        var nonce = output.AsSpan(0, NonceSizeBytes);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, TagSizeBytes);
        aes.Encrypt(nonce, plainBytes, output.AsSpan(NonceSizeBytes, plainBytes.Length), output.AsSpan(NonceSizeBytes + plainBytes.Length));

        return Convert.ToBase64String(output);
    }

    public string Unprotect(string protectedValue)
    {
        ArgumentNullException.ThrowIfNull(protectedValue);
        byte[] input;
        try
        {
            input = Convert.FromBase64String(protectedValue);
        }
        catch (FormatException exception)
        {
            throw new CryptographicException("The protected value is not valid base64.", exception);
        }

        if (input.Length < NonceSizeBytes + TagSizeBytes)
        {
            throw new CryptographicException("The protected value is too short.");
        }

        var cipherLength = input.Length - NonceSizeBytes - TagSizeBytes;
        var plainBytes = new byte[cipherLength];
        using var aes = new AesGcm(_key, TagSizeBytes);
        // Throws AuthenticationTagMismatchException (a CryptographicException) for a wrong key or altered data.
        aes.Decrypt(
            input.AsSpan(0, NonceSizeBytes),
            input.AsSpan(NonceSizeBytes, cipherLength),
            input.AsSpan(NonceSizeBytes + cipherLength),
            plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }
}
