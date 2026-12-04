namespace CoreSuite.Modules.Hr.Encryption;

/// <summary>
/// One encrypted column of an entity. The entity keeps the plain value in an unmapped property; the column is
/// mapped to a shadow property that only ever holds ciphertext (see <see cref="FieldEncryptionInterceptor"/>).
/// </summary>
/// <param name="Column">The column name; also part of the context the ciphertext is bound to.</param>
/// <param name="Required">Whether the column is <c>NOT NULL</c>.</param>
/// <param name="Read">Returns the plain value as text, or null when there is none.</param>
/// <param name="Write">Puts a decrypted value back into the entity when a row is read.</param>
/// <param name="Index">Optional blind index kept next to the ciphertext, for equality lookups.</param>
internal sealed record ProtectedField<TEntity>(
    string Column, bool Required, Func<TEntity, string?> Read, Action<TEntity, string?> Write, BlindIndex? Index = null)
{
    /// <summary>Name of the shadow property that holds the ciphertext.</summary>
    public string ShadowProperty => $"{Column}_ciphertext";

    /// <summary>
    /// The associated data of the ciphertext: schema, table, column and row id, for example
    /// <c>hr.candidates.email|0198c1d2-…</c>. A value copied into another row or column is read back under a
    /// different context and is rejected.
    /// </summary>
    public string Context(string table, Guid rowId) => $"{HrDbContext.Schema}.{table}.{Column}|{rowId:D}";
}

/// <summary>
/// A plain <c>varchar(44)</c> column holding <see cref="SharedKernel.IFieldProtector.Fingerprint"/> of the normalized value. It is
/// written by <see cref="FieldEncryptionInterceptor"/> in the same save as the ciphertext, so no code path that sets
/// the value can forget the index.
/// </summary>
internal sealed record BlindIndex(string Column, string Purpose, Func<string, string> Normalize)
{
    public const int Length = 44;
}
