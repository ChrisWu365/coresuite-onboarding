using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// One data row with its values read and its format problems. A value is <c>null</c> when the row has none or it cannot be read;
/// in the second case <c>Problems</c> holds an error for that column.
/// </summary>
internal sealed record ImportCandidateRow(
    int RowNumber,
    string? FullName,
    string? Email,
    string? PositionTitle,
    DateOnly? StartDate,
    string? Phone,
    DateOnly? DateOfBirth,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship,
    string? SiteName,
    DateOnly? SiteStartDate,
    IReadOnlyList<ImportProblem> Problems);

/// <summary>The data rows of an uploaded file and the headings the import does not know.</summary>
internal sealed record ImportSheet(IReadOnlyList<ImportCandidateRow> Rows, IReadOnlyList<string> IgnoredColumns)
{
    public static Result<ImportSheet> Read(byte[] content)
    {
        var read = WorkbookReader.Read(content);
        if (!read.IsSuccess)
        {
            return Result.Failure<ImportSheet>(read.Error);
        }

        var data = read.Value;
        if (data.Rows.Count == 0)
        {
            return Result.Failure<ImportSheet>(ImportErrors.NoRows);
        }

        Dictionary<ImportColumn, int> columns = [];
        List<string> ignored = [];
        var headings = data.Rows[0].Number == 1 ? data.Rows[0].Cells : new Dictionary<int, SheetCell>();
        foreach (var (at, cell) in headings.OrderBy(pair => pair.Key).Where(pair => pair.Value.Text.Length > 0))
        {
            var known = ImportColumns.All.FirstOrDefault(info => string.Equals(info.Heading, cell.Text, StringComparison.OrdinalIgnoreCase));
            if (known is null)
            {
                ignored.Add(cell.Text);
            }
            else if (!columns.TryAdd(known.Column, at))
            {
                return Result.Failure<ImportSheet>(ImportErrors.DuplicateColumn(known.Heading));
            }
        }

        var missing = ImportColumns.All.Where(info => info.Required && !columns.ContainsKey(info.Column)).Select(info => info.Heading).ToList();
        if (missing.Count > 0)
        {
            return Result.Failure<ImportSheet>(ImportErrors.MissingColumns(missing));
        }

        var rows = data.Rows.Where(row => row.Number > 1).Select(row => ImportRowReader.Read(row, columns, data.Date1904)).ToList();
        return rows.Count > 0
            ? Result.Success(new ImportSheet(rows, ignored))
            : Result.Failure<ImportSheet>(ImportErrors.NoRows);
    }
}
