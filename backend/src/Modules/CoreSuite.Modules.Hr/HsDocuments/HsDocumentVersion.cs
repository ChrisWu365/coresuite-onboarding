namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>One published version of an H&amp;S document and its PDF. Rows are only ever added.</summary>
public sealed class HsDocumentVersion
{
    // Used by EF Core when it materializes a row.
    private HsDocumentVersion()
    {
    }

    public Guid Id { get; private set; }

    public Guid HsDocumentId { get; private set; }

    public int Version { get; private set; }

    public Guid DocumentId { get; private set; }

    public DateTimeOffset PublishedAt { get; private set; }

    internal static HsDocumentVersion Create(Guid hsDocumentId, int version, Guid documentId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        HsDocumentId = hsDocumentId,
        Version = version,
        DocumentId = documentId,
        PublishedAt = now.ToUniversalTime(),
    };
}
