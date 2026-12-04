using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace CoreSuite.SharedKernel;

/// <summary>
/// AES-256-GCM encryption of personal information. A protected value is <c>nonce | ciphertext | tag</c>
/// (base64 of that for text): the nonce is random per call, so equal plain texts never produce equal ciphertexts,
/// and the tag makes tampering detectable. The context is passed to GCM as associated data, so it is covered by
/// the tag without being stored: decrypting under any other context fails exactly like a tampered value.
/// </summary>
public sealed class AesGcmFieldProtector : IFieldProtector
{
    public const int KeySizeBytes = 32;

    private const int NonceSizeBytes = 12;

    private const int TagSizeBytes = 16;

    private readonly byte[] _key;

    // Derived once; a different subkey from the encryption key, so a fingerprint reveals nothing about the cipher.
    private readonly byte[] _fingerprintKey;

    public AesGcmFieldProtector(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != KeySizeBytes)
        {
            throw new ArgumentException($"The data encryption key must be exactly {KeySizeBytes} bytes.", nameof(key));
        }

        _key = [.. key];
        _fingerprintKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, _key, KeySizeBytes, info: Encoding.UTF8.GetBytes("coresuite/fingerprint/v1"));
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

    /// <summary>True when this protector uses exactly the given key; lets startup recognise a key it must refuse.</summary>
    public bool UsesKey(ReadOnlySpan<byte> key) => CryptographicOperations.FixedTimeEquals(_key, key);

    public string Fingerprint(string value, string purpose)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        var purposeBytes = Encoding.UTF8.GetBytes(purpose);
        var valueBytes = Encoding.UTF8.GetBytes(value);

        // The purpose is length-prefixed, so ("ab", "c") and ("a", "bc") can never produce the same MAC input.
        var input = new byte[sizeof(int) + purposeBytes.Length + valueBytes.Length];
        // Fixed byte order: fingerprints are stored, so the encoding must not depend on the platform.
        BinaryPrimitives.WriteInt32LittleEndian(input, purposeBytes.Length);
        purposeBytes.CopyTo(input, sizeof(int));
        valueBytes.CopyTo(input, sizeof(int) + purposeBytes.Length);
        return Convert.ToBase64String(HMACSHA256.HashData(_fingerprintKey, input));
    }

    public string Protect(string plaintext, string context)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        return Convert.ToBase64String(ProtectBytes(Encoding.UTF8.GetBytes(plaintext), context));
    }

    public string Unprotect(string protectedValue, string context)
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

        return Encoding.UTF8.GetString(UnprotectBytes(input, context));
    }

    public byte[] ProtectBytes(ReadOnlySpan<byte> plaintext, string context)
    {
        var associatedData = AssociatedData(context);
        var output = new byte[NonceSizeBytes + plaintext.Length + TagSizeBytes];
        var nonce = output.AsSpan(0, NonceSizeBytes);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, TagSizeBytes);
        aes.Encrypt(
            nonce,
            plaintext,
            output.AsSpan(NonceSizeBytes, plaintext.Length),
            output.AsSpan(NonceSizeBytes + plaintext.Length),
            associatedData);

        return output;
    }

    public byte[] UnprotectBytes(ReadOnlySpan<byte> protectedBytes, string context)
    {
        var associatedData = AssociatedData(context);
        if (protectedBytes.Length < NonceSizeBytes + TagSizeBytes)
        {
            throw new CryptographicException("The protected value is too short.");
        }

        var cipherLength = protectedBytes.Length - NonceSizeBytes - TagSizeBytes;
        var plaintext = new byte[cipherLength];
        using var aes = new AesGcm(_key, TagSizeBytes);
        // Throws AuthenticationTagMismatchException (a CryptographicException) for a wrong key, another context
        // or altered data.
        aes.Decrypt(
            protectedBytes[..NonceSizeBytes],
            protectedBytes.Slice(NonceSizeBytes, cipherLength),
            protectedBytes[(NonceSizeBytes + cipherLength)..],
            plaintext,
            associatedData);

        return plaintext;
    }

    // A value without a context would decrypt anywhere, so there is no way to ask for one.
    private static byte[] AssociatedData(string context)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(context);
        return Encoding.UTF8.GetBytes(context);
    }
}
