using System.Linq.Expressions;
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

    public static readonly Error QuizRequired = new(
        ErrorKind.Validation, "quiz_required", "A mandatory document needs a quiz.", "quiz");

    public static readonly Error Inactive = new(
        ErrorKind.Conflict, "hs_document_inactive", "The H&S document is inactive. Reactivate it first.");

    /// <summary>
    /// A document every new worker has to acknowledge now: what an invitation locks, what activation assigns when it was never
    /// shown, and what completes the set-up step. One definition for the queries and, compiled, for a loaded row.
    /// </summary>
    public static readonly Expression<Func<HsDocument, bool>> IsActiveMandatory = document => document.IsActive && document.IsMandatory;

    private static readonly Func<HsDocument, bool> ActiveMandatory = IsActiveMandatory.Compile();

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

    /// <summary>Whether <see cref="IsActiveMandatory"/> holds for this row.</summary>
    public bool AppliesToNewWorkers => ActiveMandatory(this);

    public int CurrentVersion { get; private set; }

    public Guid CurrentDocumentId { get; private set; }

    /// <summary>Creates version 1 and the row that records it.</summary>
    public static (HsDocument Document, HsDocumentVersion Version) Create(
        string? title, string? description, bool isMandatory, Guid documentId, HsQuiz? quiz, HsSourceFormat sourceFormat, DateTimeOffset now)
    {
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A document is required.", nameof(documentId));
        }

        // A mandatory document is acknowledged through its quiz, so it never exists without one (AC-15.7).
        EnsureQuizFor(isMandatory, quiz);
        var document = new HsDocument
        {
            Id = Guid.CreateVersion7(),
            Title = NormalizeTitle(title),
            Description = NormalizeDescription(description),
            IsMandatory = isMandatory,
            CurrentVersion = 1,
            CurrentDocumentId = documentId,
        };
        return (document, HsDocumentVersion.Create(document.Id, 1, documentId, quiz, sourceFormat, now));
    }

    /// <summary>
    /// Throws what <see cref="PublishVersion"/> would throw, without changing anything. The publish handler calls it
    /// before the PDF is stored, so a refused request leaves no file behind.
    /// </summary>
    public void EnsureCanPublish(HsQuiz? quiz)
    {
        if (!IsActive)
        {
            throw new DomainException(Inactive);
        }

        EnsureQuizFor(IsMandatory, quiz);
    }

    /// <summary>Throws <see cref="QuizRequired"/> for a mandatory document without a quiz (AC-15.7). A handler calls it before any file is stored.</summary>
    public static void EnsureQuizFor(bool isMandatory, HsQuiz? quiz)
    {
        if (isMandatory && quiz is null)
        {
            throw new DomainException(QuizRequired);
        }
    }

    /// <summary>Makes <paramref name="documentId"/> the next version (current + 1) and returns the row that records it.</summary>
    public HsDocumentVersion PublishVersion(Guid documentId, HsQuiz? quiz, HsSourceFormat sourceFormat, DateTimeOffset now)
    {
        EnsureCanPublish(quiz);
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A document is required.", nameof(documentId));
        }

        CurrentVersion++;
        CurrentDocumentId = documentId;
        return HsDocumentVersion.Create(Id, CurrentVersion, documentId, quiz, sourceFormat, now);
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
