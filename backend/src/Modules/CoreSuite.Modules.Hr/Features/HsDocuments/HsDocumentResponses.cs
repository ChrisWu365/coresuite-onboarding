using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.HsDocuments;

/// <summary>An H&amp;S document with its current version's PDF (download through the document content endpoint).</summary>
/// <param name="Id">The H&amp;S document id.</param>
/// <param name="Title">Title, 1-200 characters.</param>
/// <param name="Description">Optional description, at most 2000 characters.</param>
/// <param name="IsMandatory">Whether employees must acknowledge the document.</param>
/// <param name="IsActive">An inactive document accepts no new version.</param>
/// <param name="CurrentVersion">The latest published version number, starting at 1.</param>
/// <param name="CurrentDocument">The PDF of the current version.</param>
/// <param name="CreatedAt">When version 1 was uploaded (UTC).</param>
public sealed record HsDocumentResponse(
    Guid Id,
    string Title,
    string? Description,
    bool IsMandatory,
    bool IsActive,
    int CurrentVersion,
    DocumentResponse CurrentDocument,
    DateTimeOffset CreatedAt)
{
    internal static HsDocumentResponse From(HsDocument document, DocumentResponse current) => new(
        document.Id,
        document.Title,
        document.Description,
        document.IsMandatory,
        document.IsActive,
        document.CurrentVersion,
        current,
        document.CreatedAt);
}

/// <summary>One published version and its PDF.</summary>
/// <param name="Version">The version number.</param>
/// <param name="Document">The PDF of this version; it stays downloadable after newer versions are published.</param>
/// <param name="PublishedAt">When the version was published (UTC).</param>
public sealed record HsDocumentVersionResponse(int Version, DocumentResponse Document, DateTimeOffset PublishedAt);

/// <summary>An H&amp;S document with every version, newest first.</summary>
/// <param name="Document">The document as listed.</param>
/// <param name="Versions">Version history, newest first.</param>
public sealed record HsDocumentDetailResponse(HsDocumentResponse Document, IReadOnlyList<HsDocumentVersionResponse> Versions);

internal static class HsDocumentErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "hs_document_not_found", "H&S document not found.");

    // The unique index caught a second publish of the same version: the caller can simply try again.
    public static readonly Error VersionConflict = new(
        ErrorKind.Conflict, "hs_document_version_conflict", "Another version was published at the same time. Reload and try again.");
}
