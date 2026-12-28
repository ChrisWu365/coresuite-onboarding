using CoreSuite.Modules.Hr.Features.Employees.Import;
using static CoreSuite.UnitTests.ImportWorkbooks;

namespace CoreSuite.UnitTests;

public class WorkbookReaderTests
{
    private static SheetContent Read(byte[] content)
    {
        var result = WorkbookReader.Read(content);
        Assert.True(result.IsSuccess, result.IsSuccess ? "" : result.Error.Message);
        return result.Value;
    }

    private static string Refusal(byte[] content)
    {
        var result = WorkbookReader.Read(content);
        Assert.False(result.IsSuccess);
        Assert.Equal("file", result.Error.Field);
        return result.Error.Code;
    }

    [Fact]
    [Trait("AC", "AC-54.4")]
    public void Reads_every_kind_of_cell()
    {
        var shared = "<si><t>Plain</t></si><si><r><t>Rich </t></r><r><t>text</t></r><rPh sb=\"0\" eb=\"1\"><t>phonetic</t></rPh></si>";
        var cells = "<row r=\"3\"><c r=\"A3\" t=\"s\"><v>0</v></c><c r=\"B3\" t=\"s\"><v>1</v></c><c r=\"C3\"><v>2.11234567E8</v></c>"
            + "<c r=\"D3\" t=\"b\"><v>1</v></c><c r=\"E3\" t=\"d\"><v>2026-03-09T00:00:00</v></c>"
            + "<c r=\"F3\" t=\"str\"><f>\"a\"&amp;\"b\"</f><v>ab</v></c><c r=\"G3\" t=\"e\"><v>#REF!</v></c>"
            + "<c r=\"H3\"><f>1+1</f></c><c r=\"I3\" s=\"1\"/></row>";

        var row = Assert.Single(Read(Book(cells, shared)).Rows);

        Assert.Equal(3, row.Number);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], row.Cells.Keys.Order());
        Assert.Equal("Plain", row.Cells[1].Text);
        Assert.Equal("Rich text", row.Cells[2].Text);
        Assert.Equal((SheetCellKind.Number, "211234567", 211234567d), (row.Cells[3].Kind, row.Cells[3].Text, row.Cells[3].Number));
        Assert.Equal("TRUE", row.Cells[4].Text);
        Assert.Equal((SheetCellKind.IsoDate, "2026-03-09T00:00:00"), (row.Cells[5].Kind, row.Cells[5].Text));
        Assert.Equal((SheetCellKind.Text, "ab"), (row.Cells[6].Kind, row.Cells[6].Text));
        Assert.Equal(SheetCellKind.Error, row.Cells[7].Kind);
    }

    [Fact]
    [Trait("AC", "AC-54.4")]
    public void White_space_control_characters_and_their_escapes_become_one_space()
    {
        var cells = Row(1, "  Ana \n\t Ng  ", "a_x0000_b_x000D__x000A_c", "_x0041_na", "_x005F_x0041_", "x_xD800_y", "_x0000_");

        var row = Assert.Single(Read(Book(cells)).Rows);

        Assert.Equal(["Ana Ng", "a b c", "Ana", "_x0041_", "x\uFFFDy"], row.Cells.OrderBy(cell => cell.Key).Select(cell => cell.Value.Text));
    }

    [Fact]
    public void Cells_without_a_reference_follow_the_one_before_and_empty_rows_are_skipped()
    {
        var cells = "<row><c t=\"inlineStr\"><is><t>a</t></is></c></row><row r=\"3\"><c r=\"C3\"><v>1</v></c><c><v>2</v></c></row>"
            + "<row r=\"4\"/><row r=\"5\"><c r=\"A5\" t=\"inlineStr\"><is><t>   </t></is></c></row>";

        var rows = Read(Book(cells)).Rows;

        Assert.Equal([1, 3], rows.Select(row => row.Number));
        Assert.Equal([3, 4], rows[1].Cells.Keys.Order());
    }

    [Fact]
    [Trait("AC", "AC-54.4")]
    public void Reads_the_first_visible_worksheet_and_the_1904_date_system()
    {
        var parts = Parts(Row(1, "hidden"));
        parts["xl/worksheets/sheet2.xml"] = Sheet(Row(1, "visible"));
        parts["xl/chartsheets/sheet1.xml"] = $"<chartsheet xmlns=\"{Main}\"/>";
        const string part = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
        parts["[Content_Types].xml"] = parts["[Content_Types].xml"].Replace(
            "</Types>",
            $"<Override PartName=\"/xl/worksheets/sheet2.xml\" ContentType=\"{part}worksheet+xml\"/>"
            + $"<Override PartName=\"/xl/chartsheets/sheet1.xml\" ContentType=\"{part}chartsheet+xml\"/></Types>",
            StringComparison.Ordinal);
        parts["xl/workbook.xml"] = Workbook(
            "<sheet name=\"a\" sheetId=\"1\" state=\"hidden\" r:id=\"rId1\"/><sheet name=\"c\" sheetId=\"3\" r:id=\"rId3\"/>"
            + "<sheet name=\"b\" sheetId=\"2\" r:id=\"rId2\"/>",
            "<workbookPr date1904=\"1\"/>");
        parts["xl/_rels/workbook.xml.rels"] = Relationships(
            Relationship("rId1", "worksheet", "worksheets/sheet1.xml"), Relationship("rId2", "worksheet", "worksheets/sheet2.xml"),
            Relationship("rId3", "chartsheet", "chartsheets/sheet1.xml"));

        var data = Read(Zip(parts));

        Assert.True(data.Date1904);
        Assert.Equal("visible", Assert.Single(data.Rows).Cells[1].Text);
    }

    [Fact]
    [Trait("AC", "AC-54.5")]
    public void A_file_that_is_no_xlsx_is_refused_with_its_reason()
    {
        var docx = Parts("");
        docx["[Content_Types].xml"] = docx["[Content_Types].xml"].Replace(
            WorkbookType, "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml", StringComparison.Ordinal);
        var macroType = Parts("");
        macroType["[Content_Types].xml"] = macroType["[Content_Types].xml"].Replace(
            WorkbookType, "application/vnd.ms-excel.sheet.macroEnabled.main+xml", StringComparison.Ordinal);
        var macroBinary = Parts("");
        macroBinary["xl/vbaProject.bin"] = "x";

        Assert.Equal("import_not_xlsx", Refusal("Name,Email\nAna,a@example.com"u8.ToArray()));
        Assert.Equal("import_not_xlsx", Refusal(Zip(docx)));
        Assert.Equal("import_not_xlsx", Refusal(Zip(new Dictionary<string, string> { ["a.txt"] = "a" })));
        Assert.Equal("import_protected", Refusal([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0]));
        Assert.Equal("import_macros", Refusal(Zip(macroType)));
        Assert.Equal("import_macros", Refusal(Zip(macroBinary)));
        Assert.Equal("import_damaged", Refusal(Book(Row(1, "a"))[..200]));
    }

    [Fact]
    [Trait("AC", "AC-54.5")]
    public void A_package_over_20_MB_unpacked_or_with_too_many_entries_is_refused()
    {
        var bomb = Parts(Row(1, "a"));
        bomb["xl/media/big.bin"] = new string('0', (int)WorkbookReader.MaxUnpackedBytes);
        var crowded = Parts(Row(1, "a"));
        for (var entry = 0; entry < 1000; entry++)
        {
            crowded[$"xl/media/{entry}.bin"] = "";
        }

        Assert.True(Zip(bomb).Length < 2 * 1024 * 1024);
        Assert.Equal("import_unpacked_too_large", Refusal(Zip(bomb)));
        Assert.Equal("import_unpacked_too_large", Refusal(Zip(crowded)));
    }

    [Fact]
    [Trait("AC", "AC-54.5")]
    public void Content_beyond_column_100_refuses_the_file_but_formatting_there_does_not()
    {
        Assert.Single(Read(Book($"<row r=\"1\">{Text("CV1", "last")}<c r=\"CW1\" s=\"1\"/></row>")).Rows);
        Assert.Equal("import_too_many_columns", Refusal(Book($"<row r=\"1\">{Text("CW1", "beyond")}</row>")));
        Assert.Equal("import_too_many_columns", Refusal(Book($"<row r=\"1\">{Text("ZZZZZZZZZZZZZZZZ1", "far")}</row>")));
    }

    [Fact]
    [Trait("AC", "AC-54.5")]
    public void At_most_500_rows_follow_the_headings()
    {
        static string Rows(int data) => string.Concat(Enumerable.Range(1, data + 1).Select(number => Row(number, "x")));

        Assert.Equal(501, Read(Book(Rows(500))).Rows.Count);
        Assert.Equal("import_too_many_rows", Refusal(Book(Rows(501))));
    }

    [Fact]
    public void A_very_long_text_is_cut_above_every_field_limit()
    {
        var shared = $"<si><t>{new string('a', 100_000)}</t></si>";

        var row = Assert.Single(Read(Book("<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c></row>", shared)).Rows);

        Assert.Equal(WorkbookReader.MaxTextLength, row.Cells[1].Text.Length);
    }
}
