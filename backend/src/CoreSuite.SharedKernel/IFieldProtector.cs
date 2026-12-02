namespace CoreSuite.SharedKernel;

/// <summary>Encrypts single values (personal information) before they are stored and decrypts them on read.</summary>
public interface IFieldProtector
{
    /// <summary>Returns a different ciphertext on every call, even for the same plain text.</summary>
    string Protect(string plaintext);

    /// <summary>Fails when the value was not produced by <see cref="Protect"/> with the same key or was altered.</summary>
    string Unprotect(string protectedValue);
}
