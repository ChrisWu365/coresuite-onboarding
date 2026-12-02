namespace CoreSuite.SharedKernel;

/// <summary>
/// Encrypts personal information (single values and file content) before it is stored and decrypts it on read.
/// Every value is bound to a <c>context</c> naming the place it is stored in (table, column and row, or the
/// storage key of a file). The context is authenticated but not stored: a ciphertext copied to any other place
/// is read back under a different context and fails to decrypt.
/// </summary>
public interface IFieldProtector
{
    /// <summary>Returns a different ciphertext on every call, even for the same plain text and context.</summary>
    string Protect(string plaintext, string context);

    /// <summary>
    /// Fails when the value was not produced by <see cref="Protect"/> with the same key and the same context,
    /// or was altered.
    /// </summary>
    string Unprotect(string protectedValue, string context);

    /// <summary>The byte form of <see cref="Protect"/>, used for file content.</summary>
    byte[] ProtectBytes(ReadOnlySpan<byte> plaintext, string context);

    /// <summary>The byte form of <see cref="Unprotect"/>.</summary>
    byte[] UnprotectBytes(ReadOnlySpan<byte> protectedBytes, string context);
}
