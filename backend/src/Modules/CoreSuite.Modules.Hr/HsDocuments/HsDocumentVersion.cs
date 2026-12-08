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

    /// <summary>The format of the uploaded file; the stored PDF is converted from it when it was a Word document.</summary>
    public HsSourceFormat SourceFormat { get; private set; } = HsSourceFormat.Pdf;

    /// <summary>The quiz of this version, or null when it has none. Never changed after the row is added.</summary>
    public HsQuiz? Quiz { get; private set; }

    internal static HsDocumentVersion Create(
        Guid hsDocumentId, int version, Guid documentId, HsQuiz? quiz, HsSourceFormat sourceFormat, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            HsDocumentId = hsDocumentId,
            Version = version,
            DocumentId = documentId,
            PublishedAt = now.ToUniversalTime(),
            SourceFormat = sourceFormat,
            Quiz = quiz,
        };
}
