namespace CoreSuite.Modules.Hr.ContractTemplates;

/// <summary>One published version of a contract template and its original <c>.docx</c>. Rows are only ever added.</summary>
public sealed class ContractTemplateVersion
{
    public const int PublishedByMaxLength = 100;

    // Used by EF Core when it materializes a row.
    private ContractTemplateVersion()
    {
    }

    public Guid Id { get; private set; }

    public Guid ContractTemplateId { get; private set; }

    public int Version { get; private set; }

    public Guid DocumentId { get; private set; }

    public DateTimeOffset PublishedAt { get; private set; }

    public string PublishedBy { get; private set; } = string.Empty;

    internal static ContractTemplateVersion Create(
        Guid contractTemplateId, int version, Guid documentId, string publishedBy, DateTimeOffset now)
    {
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A document is required.", nameof(documentId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(publishedBy);
        return new ContractTemplateVersion
        {
            Id = Guid.CreateVersion7(),
            ContractTemplateId = contractTemplateId,
            Version = version,
            DocumentId = documentId,
            PublishedAt = now.ToUniversalTime(),
            PublishedBy = publishedBy.Length > PublishedByMaxLength ? publishedBy[..PublishedByMaxLength] : publishedBy,
        };
    }
}
