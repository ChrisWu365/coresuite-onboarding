using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>
/// A health and safety document with a current version. Each version's PDF is kept (<see cref="HsDocumentVersion"/>),
/// so an old version stays downloadable. Publishing a version never touches acknowledgements (AC-05.5).
/// </summary>
public sealed class HsDocument : AuditableEntity
{
    public const int TitleMaxLength = 200;

    public const int DescriptionMaxLength = 2000;

    public static readonly Error TitleRequired = new(ErrorKind.Validation, "title_required", "Title is required.", "title");

    public static readonly Error TitleTooLong = new(
        ErrorKind.Validation, "title_too_long", $"Title must be at most {TitleMaxLength} characters.", "title");

    public static readonly Error DescriptionTooLong = new(
        ErrorKind.Validation, "description_too_long", $"Description must be at most {DescriptionMaxLength} characters.", "description");

    public static readonly Error Inactive = new(
        ErrorKind.Conflict, "hs_document_inactive", "The H&S document is inactive. Reactivate it first.");

    // Used by EF Core when it materializes a row.
    private HsDocument()
    {
    }

    public Guid Id { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public bool IsMandatory { get; private set; }

    /// <summary>An inactive document accepts no new version and no assignment; what already exists stays as it is.</summary>
    public bool IsActive { get; private set; } = true;

    public int CurrentVersion { get; private set; }

    public Guid CurrentDocumentId { get; private set; }

    /// <summary>Creates version 1 and the row that records it.</summary>
    public static (HsDocument Document, HsDocumentVersion Version) Create(
        string? title, string? description, bool isMandatory, Guid documentId, DateTimeOffset now)
    {
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A document is required.", nameof(documentId));
        }

        var document = new HsDocument
        {
            Id = Guid.CreateVersion7(),
            Title = NormalizeTitle(title),
            Description = NormalizeDescription(description),
            IsMandatory = isMandatory,
            CurrentVersion = 1,
            CurrentDocumentId = documentId,
        };
        return (document, HsDocumentVersion.Create(document.Id, 1, documentId, now));
    }

    /// <summary>
    /// Throws what <see cref="PublishVersion"/> would throw, without changing anything. The publish handler calls it
    /// before the PDF is stored, so a refused request leaves no file behind.
    /// </summary>
    public void EnsureCanPublish()
    {
        if (!IsActive)
        {
            throw new DomainException(Inactive);
        }
    }

    /// <summary>Makes <paramref name="documentId"/> the next version (current + 1) and returns the row that records it.</summary>
    public HsDocumentVersion PublishVersion(Guid documentId, DateTimeOffset now)
    {
        EnsureCanPublish();
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A document is required.", nameof(documentId));
        }

        CurrentVersion++;
        CurrentDocumentId = documentId;
        return HsDocumentVersion.Create(Id, CurrentVersion, documentId, now);
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    private static string NormalizeTitle(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        return trimmed.Length switch
        {
            0 => throw new DomainException(TitleRequired),
            > TitleMaxLength => throw new DomainException(TitleTooLong),
            _ => trimmed,
        };
    }

    // An empty description is stored as no description.
    private static string? NormalizeDescription(string? description)
    {
        var trimmed = description?.Trim();
        return trimmed switch
        {
            null or "" => null,
            { Length: > DescriptionMaxLength } => throw new DomainException(DescriptionTooLong),
            _ => trimmed,
        };
    }
}
