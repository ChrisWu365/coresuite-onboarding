using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>A column of the import template.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ImportColumn>))]
public enum ImportColumn
{
    FullName,
    Email,
    PositionTitle,
    StartDate,
    Phone,
    DateOfBirth,
    Address,
    EmergencyContactName,
    EmergencyContactPhone,
    EmergencyContactRelationship,
    SiteName,
    SiteStartDate,
}

/// <summary>What the import does with a row: imports it, skips a person who is already known, or refuses it for its errors.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ImportOutcome>))]
public enum ImportOutcome
{
    Import,
    AlreadyEmployed,
    FormerEmployee,
    Error,
}

/// <summary>One error or warning of a row. <c>Column</c> is <c>null</c> when it is about the row as a whole.</summary>
public sealed record ImportProblem(ImportColumn? Column, string Message, bool IsWarning);

/// <summary>
/// One row of the spreadsheet as it would be imported. <c>RowNumber</c> is the spreadsheet's own. A value is <c>null</c> when the
/// row has none or it cannot be read. <c>SiteStartDate</c> is <c>null</c> when the file gives none; the import then uses the day of
/// the import. <c>ExistingEmployeeId</c> is the record of a skipped person.
/// </summary>
public sealed record EmployeeImportRow(
    int RowNumber,
    string? FullName,
    string? Email,
    string? PositionTitle,
    DateOnly? StartDate,
    string? SiteName,
    DateOnly? SiteStartDate,
    ImportOutcome Outcome,
    Guid? ExistingEmployeeId,
    IReadOnlyList<ImportProblem> Problems);

/// <summary>A site the import would create, with the number of people assigned to it.</summary>
public sealed record ImportNewSite(string Name, int People);

/// <summary>How many of the people to import have a value in a column whose values the preview does not show.</summary>
public sealed record ImportFilledColumn(ImportColumn Column, int Rows);

/// <summary>
/// What importing the file would do; nothing is saved. <c>PreviewHash</c> is sent back with the import, which refuses when the
/// result would differ.
/// </summary>
public sealed record EmployeeImportPreview(
    string PreviewHash,
    int ToImport,
    int Skipped,
    int WithErrors,
    IReadOnlyList<EmployeeImportRow> Rows,
    IReadOnlyList<ImportNewSite> NewSites,
    IReadOnlyList<string> IgnoredColumns,
    IReadOnlyList<ImportFilledColumn> PersonalColumns);

/// <summary>What an import saved.</summary>
public sealed record EmployeeImportResult(int Imported, int Skipped, IReadOnlyList<string> SitesCreated);

/// <summary>The upload limits of the import.</summary>
internal static class ImportLimits
{
    public const int MaxFileBytes = 2 * 1024 * 1024;

    // The form's own overhead around the file. The memory threshold is as large, so the upload is never written to disk (AC-54.19).
    public const int MaxRequestBytes = MaxFileBytes + (64 * 1024);
}

/// <summary>Why a file as a whole is refused; every message says what to do.</summary>
internal static class ImportErrors
{
    public static readonly Error FileTooLarge = File(
        "import_file_too_large", "The file must be at most 2 MB. Remove formatting and pictures, or split the list into two files.");

    public static readonly Error NotXlsx = File(
        "import_not_xlsx", "The file is not an Excel workbook (.xlsx). Save the list as .xlsx and choose it again.");

    public static readonly Error Protected = File(
        "import_protected",
        "The file is password-protected or in the old .xls format. Remove the password, save it as .xlsx and choose it again.");

    public static readonly Error Damaged = File(
        "import_damaged", "The file is damaged and cannot be read. Open it in your spreadsheet program, save it again and choose it.");

    public static readonly Error Macros = File(
        "import_macros", "Files with macros are not accepted. Save the list as a plain .xlsx and choose it again.");

    public static readonly Error UnpackedTooLarge = File(
        "import_unpacked_too_large", "The file is too large when unpacked. Copy the list into an empty template and choose that.");

    public static readonly Error TooManyColumns = File(
        "import_too_many_columns", "The sheet has content beyond column 100. Delete those columns and choose the file again.");

    public static readonly Error NoRows = File(
        "import_no_rows", "The first sheet has no rows with people. Fill in the template and choose it again.");

    public static readonly Error TooManyRows = File(
        "import_too_many_rows", "The file has more than 500 rows. Split the list into several files and import them one by one.");

    public static Error MissingColumns(IEnumerable<string> headings) => File(
        "import_missing_columns",
        $"Row 1 is missing these headings: {string.Join(", ", headings)}. Add them, or use the template.");

    public static Error DuplicateColumn(string heading) => File(
        "import_duplicate_column", $"The heading \"{heading}\" is there twice. Delete one of the two columns.");

    public static readonly Error RowsWithErrors = File(
        "import_rows_with_errors", "Some rows need fixing. Correct the spreadsheet and upload it again.");

    public static readonly Error NothingToImport = File(
        "import_nothing", "There is nobody to import: everyone in the file is already known.");

    public static readonly Error PreviewChanged = new(
        ErrorKind.Conflict, "import_preview_changed", "Something has changed since you checked this file. Check it again.");

    private static Error File(string code, string message) => new(ErrorKind.Validation, code, message, "file");
}
