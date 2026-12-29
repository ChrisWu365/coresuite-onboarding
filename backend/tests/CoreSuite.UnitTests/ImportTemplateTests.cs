using CoreSuite.Modules.Hr.Features.Employees.Import;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-54.2")]
public class ImportTemplateTests
{
    private static readonly string[] Headings =
    [
        "Full name", "Email", "Position", "Start date", "Phone", "Date of birth", "Address", "Emergency contact name",
        "Emergency contact phone", "Emergency contact relationship", "Site", "Site start date",
    ];

    [Fact]
    public void The_first_sheet_read_back_holds_exactly_the_headings()
    {
        var content = ImportTemplate.Build();

        var read = WorkbookReader.Read(content);

        Assert.True(read.IsSuccess);
        Assert.Equal(Headings, Assert.Single(read.Value.Rows).Cells.OrderBy(cell => cell.Key).Select(cell => cell.Value.Text));
        var sheet = ImportSheet.Read(content);
        Assert.False(sheet.IsSuccess);
        Assert.Equal("import_no_rows", sheet.Error.Code);
    }

    [Fact]
    public void Phone_columns_are_text_date_columns_are_dates_and_the_second_sheet_explains_every_column()
    {
        using var stream = new MemoryStream(ImportTemplate.Build());
        using var document = SpreadsheetDocument.Open(stream, isEditable: false);
        var workbook = document.WorkbookPart!;
        var sheets = workbook.Workbook!.Descendants<Sheet>().ToList();
        Assert.Equal(["Employees", "Help"], sheets.Select(sheet => sheet.Name!.Value));
        var employees = ((WorksheetPart)workbook.GetPartById(sheets[0].Id!.Value!)).Worksheet!;
        var help = ((WorksheetPart)workbook.GetPartById(sheets[1].Id!.Value!)).Worksheet!;
        var styles = workbook.WorkbookStylesPart!.Stylesheet!;
        var formats = styles.NumberingFormats!.Elements<NumberingFormat>().ToDictionary(format => format.NumberFormatId!.Value, format => format.FormatCode!.Value);

        string Format(int column)
        {
            var style = employees!.Descendants<Column>().Single(candidate => candidate.Min!.Value <= column && candidate.Max!.Value >= column).Style!.Value;
            var id = styles.CellFormats!.Elements<CellFormat>().ElementAt((int)style).NumberFormatId!.Value;
            return id == 49 ? "@" : formats[id]!;
        }

        Assert.Equal(["@", "@"], [Format(5), Format(9)]);
        Assert.Equal(["yyyy-mm-dd", "yyyy-mm-dd", "yyyy-mm-dd"], [Format(4), Format(6), Format(12)]);
        Assert.Equal(PaneStateValues.Frozen, employees.Descendants<Pane>().Single().State!.Value);
        var lines = help.Descendants<Row>().Skip(1).Select(row => row.Elements<Cell>().First().InnerText);
        Assert.Equal(Headings, lines);
    }
}
