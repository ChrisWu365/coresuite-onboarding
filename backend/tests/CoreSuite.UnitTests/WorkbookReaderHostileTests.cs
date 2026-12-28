using CoreSuite.Modules.Hr.Features.Employees.Import;
using CsCheck;
using static CoreSuite.UnitTests.ImportWorkbooks;

namespace CoreSuite.UnitTests;

/// <summary>The file is untrusted: a broken one is answered with "damaged", never with an exception.</summary>
public class WorkbookReaderHostileTests
{
    private const string Cell = "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c></row>";

    [Theory]
    [InlineData("<row r=\"1\"><c r=\"A1\">")]
    [InlineData("<row r=\"999999999999\"><c><v>1</v></c></row>")]
    [InlineData("<row r=\"2000000\"><c><v>1</v></c></row>")]
    [InlineData("<row r=\"0\"><c><v>1</v></c></row>")]
    [InlineData("<row r=\"2\"><c><v>1</v></c></row><row r=\"1\"><c><v>1</v></c></row>")]
    [InlineData("<row r=\"1\"><c r=\"A1\"><v>1</v></c><c r=\"A1\"><v>2</v></c></row>")]
    [InlineData("<row r=\"1\"><c r=\"1A\"><v>1</v></c></row>")]
    [InlineData("<row r=\"1\"><c r=\"A1\" t=\"s\"><v>7</v></c></row>")]
    [InlineData("<row r=\"1\"><c r=\"A1\" t=\"s\"><v>-1</v></c></row>")]
    [InlineData("<row r=\"1\"><c r=\"A1\" t=\"s\"><v>99999999999999999999</v></c></row>")]
    [InlineData("<row r=\"1\"><c r=\"A1\"><v>abc</v></c></row>")]
    [InlineData("<row r=\"1\"><c r=\"A1\"><v>NaN</v></c></row>")]
    [InlineData("<row r=\"1\"><c r=\"A1\"><v>1e999</v></c></row>")]
    [InlineData("<row r=\"1\"><c r=\"A1\" t=\"nonsense\"><v>1</v></c></row>")]
    public void A_broken_sheet_is_damaged(string rows) => AssertDamaged(Book(rows, "<si><t>a</t></si>"));

    [Theory]
    [InlineData("[Content_Types].xml", "<Types")]
    [InlineData("_rels/.rels", "<Relationships")]
    [InlineData("xl/workbook.xml", "not xml")]
    [InlineData("xl/workbook.xml", "<!DOCTYPE workbook [<!ENTITY a \"aaaa\">]><workbook>&a;</workbook>")]
    [InlineData("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"/>")]
    [InlineData(SheetPart, "<!DOCTYPE worksheet [<!ENTITY a \"aaaa\">]><worksheet>&a;</worksheet>")]
    [InlineData("xl/sharedStrings.xml", "<sst><si>")]
    public void A_broken_part_is_damaged(string part, string content)
    {
        var parts = Parts(Cell, "<si><t>a</t></si>");
        parts[part] = content;

        AssertDamaged(Zip(parts));
    }

    [Theory]
    [InlineData("xl/workbook.xml")]
    [InlineData("xl/_rels/workbook.xml.rels")]
    [InlineData("_rels/.rels")]
    [InlineData(SheetPart)]
    public void A_missing_part_is_damaged(string part)
    {
        var parts = Parts(Cell, "<si><t>a</t></si>");
        parts.Remove(part);

        AssertDamaged(Zip(parts));
    }

    [Theory]
    [InlineData("worksheet", "worksheets/nothing.xml")]
    [InlineData("worksheet", "http://[broken")]
    [InlineData("worksheet", "../../../../etc/passwd")]
    [InlineData("worksheet", "workbook.xml")]
    public void A_wrong_relationship_target_is_damaged(string kind, string target)
    {
        var parts = Parts(Cell);
        parts["xl/_rels/workbook.xml.rels"] = Relationships(Relationship("rId1", kind, target));

        AssertDamaged(Zip(parts));
    }

    [Fact]
    [Trait("AC", "AC-54.5")]
    public void No_random_damage_makes_the_reader_throw()
    {
        var parts = Parts(Row(1, "a", "b") + "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>0</v></c><c r=\"B2\"><v>46090</v></c></row>", "<si><t>a</t></si>");
        var names = parts.Keys.ToArray();
        const string noise = "<>/\"'=&;!?[]0123456789-.:aZ \0";

        Gen.Select(Gen.Int[0, names.Length - 1], Gen.Int[0, 2000], Gen.Int[0, 20], Gen.Int[0, noise.Length - 1].Array[0, 8]).Sample(
            (part, at, cut, inserted) =>
            {
                var damaged = new Dictionary<string, string>(parts);
                var xml = damaged[names[part]];
                var start = at % xml.Length;
                damaged[names[part]] = xml.Remove(start, Math.Min(cut, xml.Length - start))
                    .Insert(start, new string([.. inserted.Select(index => noise[index])]));

                Assert.NotNull(WorkbookReader.Read(Zip(damaged)));
            },
            iter: 4000);
    }

    [Fact]
    public void No_flipped_byte_makes_the_reader_throw()
    {
        var content = Book(Row(1, "a", "b"));

        Gen.Select(Gen.Int[4, content.Length - 1], Gen.Byte).Sample(
            (at, value) =>
            {
                var damaged = content.ToArray();
                damaged[at] = value;

                Assert.NotNull(WorkbookReader.Read(damaged));
            },
            iter: 4000);
    }

    // A recursion per element would end the process here, which no catch can undo.
    [Theory]
    [InlineData(SheetPart)]
    [InlineData("xl/workbook.xml")]
    [InlineData("xl/sharedStrings.xml")]
    public void A_very_deeply_nested_part_is_read_or_refused(string part)
    {
        const int depth = 500_000;
        var parts = Parts(Cell, "<si><t>a</t></si>");
        var at = parts[part].LastIndexOf("</", StringComparison.Ordinal);
        parts[part] = parts[part].Insert(
            at, string.Concat(Enumerable.Repeat("<a>", depth)) + string.Concat(Enumerable.Repeat("</a>", depth)));

        Assert.NotNull(WorkbookReader.Read(Zip(parts)));
    }

    // As many elements as the unpacked limit allows: nothing of them is kept, so the file is read like any other.
    [Fact]
    public void Millions_of_empty_cells_and_rows_are_passed_over()
    {
        var rows = "<row r=\"1\">" + Text("A1", "a") + string.Concat(Enumerable.Repeat("<c/>", 2_000_000)) + "</row>"
            + string.Concat(Enumerable.Repeat("<row/>", 1_000_000));

        var result = WorkbookReader.Read(Book(rows));

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Rows);
    }

    private static void AssertDamaged(byte[] content)
    {
        var result = WorkbookReader.Read(content);

        Assert.False(result.IsSuccess);
        Assert.Equal("import_damaged", result.Error.Code);
    }
}
