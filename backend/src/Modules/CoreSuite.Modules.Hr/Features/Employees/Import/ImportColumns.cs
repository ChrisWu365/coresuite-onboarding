namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>What a column's cells hold, which decides how they are read and how the template formats them.</summary>
internal enum ImportColumnKind
{
    Text,
    Phone,
    Date,
}

/// <summary>One column of the template: its heading in row 1 and its line on the help sheet.</summary>
internal sealed record ImportColumnInfo(
    ImportColumn Column, string Heading, bool Required, ImportColumnKind Kind, string Help, string Example);

/// <summary>The one table of columns, in the order of the template: the template, the reader and the messages use it.</summary>
internal static class ImportColumns
{
    private const string DateHelp = "A date, or text such as 2026-03-09 or 9/3/2026 (day first).";

    public static readonly IReadOnlyList<ImportColumnInfo> All =
    [
        new(ImportColumn.FullName, "Full name", true, ImportColumnKind.Text, "The person's name.", "Aroha Smith"),
        new(ImportColumn.Email, "Email", true, ImportColumnKind.Text, "Each person needs their own email address.", "aroha@example.com"),
        new(ImportColumn.PositionTitle, "Position", true, ImportColumnKind.Text, "The person's job title.", "Site supervisor"),
        new(ImportColumn.StartDate, "Start date", true, ImportColumnKind.Date,
            "The first day of work, today or earlier. " + DateHelp, "2024-05-13"),
        new(ImportColumn.Phone, "Phone", false, ImportColumnKind.Phone, "Keep the leading 0.", "021 123 4567"),
        new(ImportColumn.DateOfBirth, "Date of birth", false, ImportColumnKind.Date, DateHelp, "1990-11-02"),
        new(ImportColumn.Address, "Address", false, ImportColumnKind.Text, "Where the person lives.", "1 Queen Street, Auckland"),
        new(ImportColumn.EmergencyContactName, "Emergency contact name", false, ImportColumnKind.Text,
            "Who to call in an emergency.", "Sam Smith"),
        new(ImportColumn.EmergencyContactPhone, "Emergency contact phone", false, ImportColumnKind.Phone,
            "Keep the leading 0.", "027 765 4321"),
        new(ImportColumn.EmergencyContactRelationship, "Emergency contact relationship", false, ImportColumnKind.Text,
            "How the contact is related to the person.", "Partner"),
        new(ImportColumn.SiteName, "Site", false, ImportColumnKind.Text,
            "Where the person works. A new name creates a site.", "Harbour yard"),
        new(ImportColumn.SiteStartDate, "Site start date", false, ImportColumnKind.Date,
            "The first day at the site; without one, the day of the import. " + DateHelp, "2025-02-01"),
    ];

    public static string Heading(ImportColumn column) => All.Single(info => info.Column == column).Heading;
}
