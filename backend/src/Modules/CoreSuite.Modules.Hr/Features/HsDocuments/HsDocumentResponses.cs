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
/// <param name="PendingCount">Employees whose row for the current version is still <c>Pending</c>.</param>
/// <param name="AcknowledgedCount">Employees who acknowledged the current version.</param>
public sealed record HsDocumentResponse(
    Guid Id,
    string Title,
    string? Description,
    bool IsMandatory,
    bool IsActive,
    int CurrentVersion,
    DocumentResponse CurrentDocument,
    DateTimeOffset CreatedAt,
    int PendingCount,
    int AcknowledgedCount)
{
    internal static HsDocumentResponse From(HsDocument document, DocumentResponse current, int pending, int acknowledged) => new(
        document.Id,
        document.Title,
        document.Description,
        document.IsMandatory,
        document.IsActive,
        document.CurrentVersion,
        current,
        document.CreatedAt,
        pending,
        acknowledged);
}

/// <summary>One published version and its PDF.</summary>
/// <param name="Version">The version number.</param>
/// <param name="Document">The PDF of this version; it stays downloadable after newer versions are published.</param>
/// <param name="PublishedAt">When the version was published (UTC).</param>
/// <param name="SourceFormat">The format of the uploaded file; a Word upload is stored as a PDF.</param>
/// <param name="Quiz">The questions of this version, or null when it has no quiz.</param>
public sealed record HsDocumentVersionResponse(
    int Version,
    DocumentResponse Document,
    DateTimeOffset PublishedAt,
    HsSourceFormat SourceFormat,
    IReadOnlyList<HsQuizQuestionResponse>? Quiz)
{
    internal static HsDocumentVersionResponse From(HsDocumentVersion version, DocumentResponse document) => new(
        version.Version,
        document,
        version.PublishedAt,
        version.SourceFormat,
        version.Quiz?.Questions.Select(HsQuizQuestionResponse.From).ToList());
}

/// <summary>One multiple-choice question of a quiz. Also the shape of each item of the <c>quiz</c> form field of an upload.</summary>
/// <param name="Text">The question, 1-500 characters.</param>
/// <param name="Options">2-5 answers of 1-200 characters, distinct ignoring case.</param>
/// <param name="CorrectOptionIndex">Zero-based index in <c>Options</c> of the one correct answer.</param>
public sealed record HsQuizQuestionResponse(string Text, IReadOnlyList<string> Options, int CorrectOptionIndex)
{
    internal static HsQuizQuestionResponse From(HsQuizQuestion question) => new(question.Text, question.Options, question.CorrectOptionIndex);
}

/// <summary>An H&amp;S document with every version, newest first.</summary>
/// <param name="Document">The document as listed.</param>
/// <param name="Versions">Version history, newest first.</param>
public sealed record HsDocumentDetailResponse(HsDocumentResponse Document, IReadOnlyList<HsDocumentVersionResponse> Versions);

internal static class HsDocumentErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "hs_document_not_found", "H&S document not found.");

    // The converter failed or answered something that is not a PDF: nothing was stored (AC-15.4).
    public static readonly Error ConverterUnavailable = new(
        ErrorKind.BadGateway, "hs_converter_unavailable", "The Word document could not be converted to PDF right now, so nothing was saved. Try again in a moment.");

    public static readonly Error QuizMalformed = new(
        ErrorKind.Validation, "quiz_invalid", "The quiz must be a JSON array of questions, each with text, options and correctOptionIndex.", "quiz");

    public static readonly Error UnknownEmployee = new(
        ErrorKind.Validation, "employee_unknown", "One or more employees do not exist.", "employeeIds");

    public static readonly Error EmployeeNotEligible = new(
        ErrorKind.Conflict, "employee_not_eligible", "An employee in this status cannot be assigned an H&S document. Nobody was assigned.");

    // An H&S link needs the same eligible status as an assignment.
    public static readonly Error LinkNotEligible = new(
        ErrorKind.Conflict, "employee_not_eligible", "An employee in this status has no H&S link.");

    // The unique index caught a second assignment of the same version: the caller can simply try again.
    public static readonly Error AssignmentConflict = new(
        ErrorKind.Conflict, "hs_assignment_conflict", "The assignment changed at the same time. Reload and try again.");

    // The unique index caught a second publish of the same version: the caller can simply try again.
    public static readonly Error VersionConflict = new(
        ErrorKind.Conflict, "hs_document_version_conflict", "Another version was published at the same time. Reload and try again.");
}
