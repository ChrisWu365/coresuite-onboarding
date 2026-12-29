using System.Text;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>The description inside the ZIP (AC-51.8), written from the same catalogue as the data.</summary>
internal static class ExportReadme
{
    public static string Text(IReadOnlyList<ExportTableSpec> tables, IEnumerable<string> leftOut)
    {
        var text = new StringBuilder("""
            CoreSuite company data export

            data/json/  every table with exact values. Dates are ISO 8601, times are UTC.
            data/csv/   the same rows and columns for spreadsheets (UTF-8). A text that starts with =, +, -, @ (or their
                        full-width forms), a tab or a line break, also after leading blanks, has an apostrophe in front of it
                        in the CSV file, so that no spreadsheet runs it as a formula. The JSON file holds the exact text.
            files/      every file, in a folder per person. The table documents gives the path of each.
            manifest.json  every data file with its columns and number of rows, every file with its size and SHA-256,
                        and the files that could not be read.

            Columns ending in _id hold the id of a row of the table they name. Account ids (created_by, actor, viewer_id,
            requested_by) are turned into email addresses by the table accounts. "CoreSuite administrator" is the operator.

            YOU MUST KEEP YOUR RECORDS YOURSELF. The employer, not CoreSuite, has to keep them:
              - wage, time, holiday and leave records: 6 years;
              - employment agreements, H&S acknowledgements and right to work evidence: 7 years after the employment ends
                (no period was found for some of these: this is a cautious choice);
              - tax code declarations and KiwiSaver forms: 7 years;
              - details of applicants you did not employ: destroy them once you have no purpose for them.
            This is not legal advice.

            LEFT OUT EVERYWHERE: tenant_id (the manifest names the company); passwords, two-factor secrets, recovery codes and
            sign-in tokens; the operator's own notes about your company and its sign-in settings.

            ALSO LEFT OUT

            """);
        foreach (var line in leftOut)
        {
            text.Append("- ").Append(line).Append('\n');
        }

        text.Append("\nTABLES\n");
        foreach (var table in tables)
        {
            text.Append('\n').Append(table.Name).Append(": ").Append(table.Description).Append('\n');
            foreach (var (column, reason) in table.LeftOut)
            {
                text.Append("  left out: ").Append(column).Append(" (").Append(reason).Append(")\n");
            }
        }

        return text.ToString();
    }
}
