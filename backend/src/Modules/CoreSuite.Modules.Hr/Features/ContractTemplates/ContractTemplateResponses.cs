using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates;

/// <summary>A contract template with its latest version.</summary>
/// <param name="Id">The template id.</param>
/// <param name="Title">Title, 1-200 characters, unique ignoring case.</param>
/// <param name="IsActive">An inactive template accepts no new version and is not offered for new contracts.</param>
/// <param name="LatestVersion">The latest published version number, starting at 1.</param>
/// <param name="LatestPublishedAt">When the latest version was published (UTC).</param>
/// <param name="UpdatedAt">When the template last changed (UTC); the list is ordered by it, newest first.</param>
public sealed record ContractTemplateResponse(
    Guid Id, string Title, bool IsActive, int LatestVersion, DateTimeOffset LatestPublishedAt, DateTimeOffset UpdatedAt)
{
    internal static ContractTemplateResponse From(ContractTemplate template, DateTimeOffset latestPublishedAt) => new(
        template.Id, template.Title, template.IsActive, template.CurrentVersion, latestPublishedAt, template.UpdatedAt);
}

/// <summary>One published version and its original Word file.</summary>
/// <param name="Version">The version number.</param>
/// <param name="FileName">The name the file was uploaded under.</param>
/// <param name="DocumentId">The stored <c>.docx</c>; download it through the document content endpoint.</param>
/// <param name="PublishedAt">When the version was published (UTC).</param>
/// <param name="PublishedBy">Who published it.</param>
/// <param name="IsLatest">Whether this is the template's latest version.</param>
public sealed record ContractTemplateVersionResponse(
    int Version, string FileName, Guid DocumentId, DateTimeOffset PublishedAt, string PublishedBy, bool IsLatest);

/// <summary>A contract template with every version, newest first.</summary>
/// <param name="Template">The template as listed.</param>
/// <param name="Versions">Version history, newest first.</param>
public sealed record ContractTemplateDetailResponse(ContractTemplateResponse Template, IReadOnlyList<ContractTemplateVersionResponse> Versions);

internal static class ContractTemplateErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "contract_template_not_found", "Contract template not found.");

    public static readonly Error DuplicateTitle = new(
        ErrorKind.Conflict, "contract_template_title_taken", "A contract template with this title already exists.", "title");

    // The unique index caught a second publish of the same version: the caller can simply try again.
    public static readonly Error VersionConflict = new(
        ErrorKind.Conflict, "contract_template_version_conflict", "Another version was published at the same time. Reload and try again.");

    public static readonly Error Unreadable = new(
        ErrorKind.Validation, "template_unreadable", "The file is not a valid Word document.", "file");

    public static readonly Error ConverterUnavailable = new(
        ErrorKind.BadGateway, "pdf_converter_unavailable", "The preview is not available right now. Try again in a moment.");
}
