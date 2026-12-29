using System.Globalization;
using System.Text;
using CoreSuite.SharedKernel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// Streams the cells of one worksheet. Nothing is loaded as a tree: a part within the size limit can still hold millions of
/// elements. A refusal is thrown as <see cref="DomainException"/> and turned into a result by <see cref="WorkbookReader"/>.
/// </summary>
internal static class SheetReader
{
    private const int LastExcelRow = 1_048_576;

    // Far above what is left of a text after CellText.Clean, also when every character is written as an escape.
    private const int MaxRawTextLength = 64 * 1024;

    public static List<SheetRow> Rows(WorksheetPart worksheet, SharedStringTablePart? sharedStrings)
    {
        List<SheetRow> rows = [];
        Dictionary<int, SheetCell> cells = [];
        // Read only when a cell asks for it, and then once.
        var shared = new Lazy<List<string>>(() => SharedStrings(sharedStrings));
        var (number, column) = (0, 0);
        using var reader = OpenXmlReader.Create(worksheet);
        while (reader.Read())
        {
            if (reader.ElementType == typeof(Row) && reader.IsStartElement)
            {
                number = RowNumber(WorkbookReader.Attribute(reader, "r"), number);
                (cells, column) = ([], 0);
            }
            else if (reader.ElementType == typeof(Row))
            {
                EndRow(rows, number, cells);
            }
            else if (reader.ElementType == typeof(Cell) && reader.IsStartElement)
            {
                column = Column(WorkbookReader.Attribute(reader, "r"), column);
                Add(cells, column, ReadCell(reader, shared));
            }
        }

        return rows;
    }

    // A row without content is passed over; row 1 holds the headings and does not count towards the limit.
    private static void EndRow(List<SheetRow> rows, int number, Dictionary<int, SheetCell> cells)
    {
        if (cells.Count == 0)
        {
            return;
        }

        rows.Add(new SheetRow(number, cells));
        var dataRows = rows.Count - (rows[0].Number == 1 ? 1 : 0);
        if (dataRows > WorkbookReader.MaxDataRows)
        {
            throw new DomainException(ImportErrors.TooManyRows);
        }
    }

    private static void Add(Dictionary<int, SheetCell> cells, int column, SheetCell? cell)
    {
        if (cell is null)
        {
            return;
        }

        if (column > WorkbookReader.MaxColumns)
        {
            throw new DomainException(ImportErrors.TooManyColumns);
        }

        cells[column] = cell;
    }

    private static SheetCell? ReadCell(OpenXmlReader reader, Lazy<List<string>> shared)
    {
        var type = WorkbookReader.Attribute(reader, "t");
        var (value, inline) = Content(reader);
        return ToCell(type, value, inline, shared);
    }

    // Rows and cells must move forwards, so none is read twice. Either may leave its reference out.
    private static int RowNumber(string? reference, int previous)
    {
        var number = previous + 1;
        if (reference is not null && !int.TryParse(reference, NumberStyles.None, CultureInfo.InvariantCulture, out number))
        {
            throw new DomainException(ImportErrors.Damaged);
        }

        return number > previous && number <= LastExcelRow ? number : throw new DomainException(ImportErrors.Damaged);
    }

    private static int Column(string? reference, int previous)
    {
        if (reference is null)
        {
            return previous + 1;
        }

        var letters = 0;
        var column = 0;
        while (letters < reference.Length && char.IsAsciiLetterUpper(reference[letters]))
        {
            // Held just beyond the limit, so that no length of letters overflows.
            column = Math.Min((column * 26) + (reference[letters++] - 'A' + 1), WorkbookReader.MaxColumns + 1);
        }

        var digits = reference.AsSpan(letters);
        var valid = letters > 0 && digits.Length > 0 && !digits.ContainsAnyExceptInRange('0', '9')
            && (column > previous || column > WorkbookReader.MaxColumns);
        return valid ? column : throw new DomainException(ImportErrors.Damaged);
    }

    // The saved value and the text of the element the reader stands on, up to its end. Phonetic guides are not part of a text.
    private static (string? Value, string? Text) Content(OpenXmlReader reader)
    {
        var depth = reader.Depth;
        var phonetic = 0;
        string? value = null;
        StringBuilder? text = null;
        while (reader.Read() && !(reader.IsEndElement && reader.Depth == depth))
        {
            if (reader.ElementType == typeof(PhoneticRun))
            {
                phonetic += reader.IsStartElement ? 1 : -1;
            }
            else if (reader.IsStartElement && reader.ElementType == typeof(CellValue))
            {
                value = reader.GetText();
            }
            // A text may consist of any number of runs, so no more of them are joined once it is long enough.
            else if (reader.IsStartElement && reader.ElementType == typeof(Text) && phonetic == 0 && !(text?.Length >= MaxRawTextLength))
            {
                (text ??= new StringBuilder()).Append(reader.GetText());
            }
        }

        return (value, text?.ToString());
    }

    private static List<string> SharedStrings(SharedStringTablePart? part)
    {
        List<string> strings = [];
        if (part is null)
        {
            return strings;
        }

        using var reader = OpenXmlReader.Create(part);
        while (reader.Read())
        {
            if (reader.IsStartElement && reader.ElementType == typeof(SharedStringItem))
            {
                strings.Add(CellText.Clean(Content(reader).Text ?? string.Empty));
            }
        }

        return strings;
    }

    // Null for a cell without content. A formula counts with the value the spreadsheet program saved.
    private static SheetCell? ToCell(string? type, string? value, string? inline, Lazy<List<string>> shared)
    {
        if (type == "e")
        {
            return new SheetCell(SheetCellKind.Error, string.Empty);
        }

        if ((type == "inlineStr" ? inline : value) is not { Length: > 0 } raw)
        {
            return null;
        }

        return type switch
        {
            null or "n" => Number(raw),
            "s" => Text(SharedString(raw, shared.Value)),
            "inlineStr" or "str" => Text(CellText.Clean(raw)),
            "b" => Text(raw == "1" ? "TRUE" : "FALSE"),
            "d" => new SheetCell(SheetCellKind.IsoDate, CellText.Clean(raw)),
            _ => throw new DomainException(ImportErrors.Damaged),
        };
    }

    private static SheetCell? Text(string text) => text.Length == 0 ? null : new SheetCell(SheetCellKind.Text, text);

    private static string SharedString(string index, List<string> shared) =>
        int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out var at) && at < shared.Count
            ? shared[at]
            : throw new DomainException(ImportErrors.Damaged);

    private static SheetCell Number(string raw) =>
        double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
            ? new SheetCell(SheetCellKind.Number, CellText.Clean(number.ToString("0.##########", CultureInfo.InvariantCulture)), number)
            : throw new DomainException(ImportErrors.Damaged);
}
