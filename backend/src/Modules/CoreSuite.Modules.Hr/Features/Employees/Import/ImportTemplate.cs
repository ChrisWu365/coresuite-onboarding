using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>The <c>.xlsx</c> an HR member fills in, built from <see cref="ImportColumns"/>: no binary file lives in the repository.</summary>
internal static class ImportTemplate
{
    public const string FileName = "employee-import-template.xlsx";

    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    // Positions in the style sheet's cell formats.
    private const uint Heading = 1;
    private const uint AsText = 2;
    private const uint AsDate = 3;

    private const uint TextFormat = 49; // Excel's built-in "@": a leading 0 stays.
    private const uint DateFormat = 164; // The first free id for an own format.

    public static byte[] Build()
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            workbook.AddNewPart<WorkbookStylesPart>().Stylesheet = Styles();
            var sheets = new Sheets();
            sheets.Append(new Sheet { Name = "Employees", SheetId = 1, Id = Add(workbook, Employees()) });
            sheets.Append(new Sheet { Name = "Help", SheetId = 2, Id = Add(workbook, Help()) });
            workbook.Workbook = new Workbook(sheets);
        }

        return stream.ToArray();
    }

    private static string Add(WorkbookPart workbook, Worksheet worksheet)
    {
        var part = workbook.AddNewPart<WorksheetPart>();
        part.Worksheet = worksheet;
        return workbook.GetIdOfPart(part);
    }

    private static Worksheet Employees()
    {
        var frozen = new SheetViews(new SheetView(
            new Pane { VerticalSplit = 1, TopLeftCell = "A2", ActivePane = PaneValues.BottomLeft, State = PaneStateValues.Frozen })
        { WorkbookViewId = 0 });
        var columns = new Columns(ImportColumns.All.Select((info, index) =>
        {
            var column = new Column { Min = (uint)index + 1, Max = (uint)index + 1, Width = 26, CustomWidth = true };
            if (info.Kind != ImportColumnKind.Text)
            {
                column.Style = info.Kind == ImportColumnKind.Phone ? AsText : AsDate;
            }

            return column;
        }));
        var headings = new Row(ImportColumns.All.Select(info => Text(info.Heading, Heading)));
        return new Worksheet(frozen, columns, new SheetData(headings));
    }

    private static Worksheet Help()
    {
        var data = new SheetData(Line(Heading, "Column", "Required", "How to fill it in", "Example"));
        data.Append(ImportColumns.All.Select(info => Line(0, info.Heading, info.Required ? "Yes" : "No", info.Help, info.Example)));
        var columns = new Columns(
            new Column { Min = 1, Max = 1, Width = 32, CustomWidth = true },
            new Column { Min = 2, Max = 2, Width = 10, CustomWidth = true },
            new Column { Min = 3, Max = 3, Width = 90, CustomWidth = true },
            new Column { Min = 4, Max = 4, Width = 28, CustomWidth = true });
        return new Worksheet(columns, data);
    }

    private static Row Line(uint style, params string[] values) => new(values.Select(value => Text(value, style)));

    private static Cell Text(string value, uint style) =>
        new(new InlineString(new Text(value))) { DataType = CellValues.InlineString, StyleIndex = style };

    private static Stylesheet Styles() => new(
        new NumberingFormats(new NumberingFormat { NumberFormatId = DateFormat, FormatCode = "yyyy-mm-dd" }),
        new Fonts(new Font(), new Font(new Bold())),
        new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }), new Fill(new PatternFill { PatternType = PatternValues.Gray125 })),
        new Borders(new Border()),
        new CellStyleFormats(new CellFormat()),
        new CellFormats(
            new CellFormat(),
            new CellFormat { FontId = 1, ApplyFont = true },
            new CellFormat { NumberFormatId = TextFormat, ApplyNumberFormat = true },
            new CellFormat { NumberFormatId = DateFormat, ApplyNumberFormat = true }));
}
