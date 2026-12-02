namespace CoreSuite.Modules.Hr.Encryption;

/// <summary>
/// One encrypted column of an entity. The entity keeps the plain value in an unmapped property; the column is
/// mapped to a shadow property that only ever holds ciphertext (see <see cref="FieldEncryptionInterceptor"/>).
/// </summary>
/// <param name="Column">The column name; also part of the context the ciphertext is bound to.</param>
/// <param name="Required">Whether the column is <c>NOT NULL</c>.</param>
/// <param name="Read">Returns the plain value as text, or null when there is none.</param>
/// <param name="Write">Puts a decrypted value back into the entity when a row is read.</param>
internal sealed record ProtectedField<TEntity>(string Column, bool Required, Func<TEntity, string?> Read, Action<TEntity, string?> Write)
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
