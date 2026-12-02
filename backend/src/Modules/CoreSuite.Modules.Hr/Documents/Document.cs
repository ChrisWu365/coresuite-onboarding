using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Documents;

/// <summary>Metadata of a stored file. The content itself lives behind <see cref="IFileStorageService"/>.</summary>
public sealed class Document : AuditableEntity
{
    public Guid Id { get; init; }

    public required short DocumentTypeId { get; init; }

    public DocumentType? DocumentType { get; init; }

    /// <summary>The name the user uploaded the file under. Display only; never used to build a path.</summary>
    public required string OriginalFileName { get; init; }

    public required string ContentType { get; init; }

    public required long SizeBytes { get; init; }

    /// <summary>Server-generated key returned by <see cref="IFileStorageService.UploadAsync"/>.</summary>
    public required string StorageKey { get; init; }
}
