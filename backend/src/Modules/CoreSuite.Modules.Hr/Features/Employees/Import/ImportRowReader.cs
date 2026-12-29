namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// Reads the values of one row by its columns. No message repeats what a cell holds: the values of several columns are
/// personal details the preview does not show (AC-54.8).
/// </summary>
internal sealed class ImportRowReader
{
    private readonly SheetRow _row;
    private readonly IReadOnlyDictionary<ImportColumn, int> _columns;
    private readonly bool _date1904;
    private readonly List<ImportProblem> _problems = [];

    private ImportRowReader(SheetRow row, IReadOnlyDictionary<ImportColumn, int> columns, bool date1904)
    {
        (_row, _columns, _date1904) = (row, columns, date1904);
    }

    public static ImportCandidateRow Read(SheetRow row, IReadOnlyDictionary<ImportColumn, int> columns, bool date1904)
    {
        var reader = new ImportRowReader(row, columns, date1904);
        // In the order of the columns, which is the order the problems are listed in.
        return new ImportCandidateRow(
            row.Number,
            reader.Text(ImportColumn.FullName),
            reader.Text(ImportColumn.Email),
            reader.Text(ImportColumn.PositionTitle),
            reader.Date(ImportColumn.StartDate),
            reader.Phone(ImportColumn.Phone),
            reader.Date(ImportColumn.DateOfBirth),
            reader.Text(ImportColumn.Address),
            reader.Text(ImportColumn.EmergencyContactName),
            reader.Phone(ImportColumn.EmergencyContactPhone),
            reader.Text(ImportColumn.EmergencyContactRelationship),
            reader.Text(ImportColumn.SiteName),
            reader.Date(ImportColumn.SiteStartDate),
            reader._problems);
    }

    private SheetCell? Cell(ImportColumn column)
    {
        var cell = _columns.TryGetValue(column, out var at) ? _row.Cells.GetValueOrDefault(at) : null;
        if (cell?.Kind != SheetCellKind.Error)
        {
            return cell;
        }

        Add(column, $"{ImportColumns.Heading(column)} holds an Excel error. Correct the cell.");
        return null;
    }

    private string? Text(ImportColumn column) => Cell(column)?.Text;

    private string? Phone(ImportColumn column)
    {
        var cell = Cell(column);
        if (cell?.Kind == SheetCellKind.Number)
        {
            Add(column, $"{ImportColumns.Heading(column)} was stored as a number, so a leading 0 may be missing. Check it.", isWarning: true);
        }

        return cell?.Text;
    }

    private DateOnly? Date(ImportColumn column)
    {
        if (Cell(column) is not { } cell)
        {
            return null;
        }

        var date = cell.Kind switch
        {
            SheetCellKind.Number => ImportDates.FromSerial(cell.Number, _date1904),
            // An ISO date cell may carry a time, which is dropped.
            SheetCellKind.IsoDate => ImportDates.FromText(cell.Text.Split('T')[0]),
            _ => ImportDates.FromText(cell.Text),
        };
        if (date is null)
        {
            Add(column, $"{ImportColumns.Heading(column)} is not a date. Use a date such as 2026-03-09 or 9/3/2026 (day first).");
        }

        return date;
    }

    private void Add(ImportColumn column, string message, bool isWarning = false) =>
        _problems.Add(new ImportProblem(column, message, isWarning));
}
