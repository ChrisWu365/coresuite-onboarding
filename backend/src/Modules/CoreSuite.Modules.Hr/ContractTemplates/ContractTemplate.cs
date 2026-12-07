using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.ContractTemplates;

/// <summary>
/// A named employment agreement template (a Word file) with a version history. Each published version keeps its
/// original <c>.docx</c> (<see cref="ContractTemplateVersion"/>); a published version is never changed or deleted.
/// </summary>
public sealed class ContractTemplate : AuditableEntity
{
    public const int TitleMaxLength = 200;

    public static readonly Error TitleRequired = new(ErrorKind.Validation, "title_required", "Title is required.", "title");

    public static readonly Error TitleTooLong = new(
        ErrorKind.Validation, "title_too_long", $"Title must be at most {TitleMaxLength} characters.", "title");

    public static readonly Error Inactive = new(
        ErrorKind.Conflict, "contract_template_inactive", "The contract template is inactive. Reactivate it first.");

    // Used by EF Core when it materializes a row.
    private ContractTemplate()
    {
    }

    public Guid Id { get; private set; }

    public string Title { get; private set; } = string.Empty;

    /// <summary>An inactive template accepts no new version and is not offered for new contracts (Slice 13).</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>The number of the latest published version, starting at 1; "latest" is derived from it.</summary>
    public int CurrentVersion { get; private set; }

    /// <summary>Creates the template with version 1 and the row that records it.</summary>
    public static (ContractTemplate Template, ContractTemplateVersion Version) Create(
        string? title, Guid documentId, string publishedBy, DateTimeOffset now)
    {
        var template = new ContractTemplate { Id = Guid.CreateVersion7(), Title = NormalizeTitle(title), CurrentVersion = 1 };
        return (template, ContractTemplateVersion.Create(template.Id, 1, documentId, publishedBy, now));
    }

    /// <summary>
    /// Throws what <see cref="PublishVersion"/> would throw, without changing anything. The publish handler calls it
    /// before the file is stored, so a refused request leaves no file behind.
    /// </summary>
    public void EnsureCanPublish()
    {
        if (!IsActive)
        {
            throw new DomainException(Inactive);
        }
    }

    /// <summary>Makes <paramref name="documentId"/> the next version (current + 1) and returns the row that records it.</summary>
    public ContractTemplateVersion PublishVersion(Guid documentId, string publishedBy, DateTimeOffset now)
    {
        EnsureCanPublish();
        CurrentVersion++;
        return ContractTemplateVersion.Create(Id, CurrentVersion, documentId, publishedBy, now);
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
}
