using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Documents;

/// <summary>Metadata of a stored file. The content itself lives behind <see cref="IFileStorageService"/>.</summary>
public sealed class Document : AuditableEntity
{
    public const int FileNameMaxLength = 255;

    private string _originalFileName = string.Empty;
    private string _contentType = string.Empty;
    private long _sizeBytes;
    private string _storageKey = string.Empty;

    public Guid Id { get; init; }

    public required short DocumentTypeId { get; init; }

    public DocumentType? DocumentType { get; init; }

    /// <summary>The candidate the file belongs to. A candidate has at most one document per type.</summary>
    public Guid? CandidateId { get; init; }

    /// <summary>The employee the file belongs to once its candidate has been converted.</summary>
    public Guid? EmployeeId { get; private set; }

    /// <summary>The name the user uploaded the file under. Display only; never used to build a path.</summary>
    public required string OriginalFileName
    {
        get => _originalFileName;
        init => _originalFileName = value;
    }

    public required string ContentType
    {
        get => _contentType;
        init => _contentType = value;
    }

    public required long SizeBytes
    {
        get => _sizeBytes;
        init => _sizeBytes = value;
    }

    /// <summary>Server-generated key returned by <see cref="IFileStorageService.UploadAsync"/>.</summary>
    public required string StorageKey
    {
        get => _storageKey;
        init => _storageKey = value;
    }

    /// <summary>A document uploaded straight to an employee: it has no candidate.</summary>
    public static Document ForEmployee(Guid employeeId, short documentTypeId, string originalFileName, string contentType, long sizeBytes, string storageKey)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("An employee id is required.", nameof(employeeId));
        }

        return new Document
        {
            DocumentTypeId = documentTypeId,
            EmployeeId = employeeId,
            OriginalFileName = originalFileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            StorageKey = storageKey,
        };
    }

    /// <summary>A health and safety PDF: owned by no candidate and no employee.</summary>
    public static Document ForHsDocument(string originalFileName, string contentType, long sizeBytes, string storageKey) => new()
    {
        DocumentTypeId = DocumentTypeIds.HsDocs,
        OriginalFileName = originalFileName,
        ContentType = contentType,
        SizeBytes = sizeBytes,
        StorageKey = storageKey,
    };

    /// <summary>A contract template <c>.docx</c>: owned by no candidate and no employee.</summary>
    public static Document ForContractTemplate(string originalFileName, string contentType, long sizeBytes, string storageKey) => new()
    {
        DocumentTypeId = DocumentTypeIds.ContractTemplates,
        OriginalFileName = originalFileName,
        ContentType = contentType,
        SizeBytes = sizeBytes,
        StorageKey = storageKey,
    };

    /// <summary>
    /// Hands the document over to the employee its candidate became. The candidate stays on the document, so
    /// where it came from is kept.
    /// </summary>
    public void AssignToEmployee(Guid employeeId)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("An employee id is required.", nameof(employeeId));
        }

        // A document has one owner for good: nothing in the system moves it from one employee to another.
        if (EmployeeId is { } current && current != employeeId)
        {
            throw new InvalidOperationException("The document already belongs to another employee.");
        }

        EmployeeId = employeeId;
    }

    /// <summary>
    /// Points this document at a newly stored file and returns the key of the file it replaces, which the caller
    /// deletes from storage once the change is saved.
    /// </summary>
    public string ReplaceContent(string originalFileName, string contentType, long sizeBytes, string storageKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentOutOfRangeException.ThrowIfNegative(sizeBytes);

        var replacedStorageKey = _storageKey;
        _originalFileName = originalFileName;
        _contentType = contentType;
        _sizeBytes = sizeBytes;
        _storageKey = storageKey;
        return replacedStorageKey;
    }
}
