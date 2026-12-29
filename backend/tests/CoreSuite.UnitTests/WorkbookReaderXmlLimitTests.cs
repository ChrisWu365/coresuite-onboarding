using System.Text;
using CoreSuite.Modules.Hr.Features.Employees.Import;
using static CoreSuite.UnitTests.ImportWorkbooks;
using static CoreSuite.UnitTests.XmlPadding;

namespace CoreSuite.UnitTests;

/// <summary>
/// A part is checked before anything parses it: a tiny file must not cost seconds of processor time or hundreds of megabytes
/// through deep nesting, a huge tag or a huge text (AC-54.5).
/// </summary>
[Trait("AC", "AC-54.5")]
public class WorkbookReaderXmlLimitTests
{
    private const string Cell = "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c></row>";
    private const int Over = 300 * 1024;
    private const long MemoryBound = 100L * 1024 * 1024;

    private static readonly string[] Checked =
        ["[Content_Types].xml", "_rels/.rels", "xl/workbook.xml", SheetPart, "xl/sharedStrings.xml"];

    public static TheoryData<string, string> Hostile()
    {
        var data = new TheoryData<string, string>();
        foreach (var part in Checked)
        {
            foreach (var kind in new[] { "deep", "tag", "text", "comment", "cdata", "instruction", "utf16" })
            {
                data.Add(part, kind);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Hostile))]
    public void A_hostile_part_is_damaged(string part, string kind)
    {
        var parts = Parts(Cell, "<si><t>a</t></si>").ToDictionary(pair => pair.Key, pair => Encoding.UTF8.GetBytes(pair.Value));
        var xml = Encoding.UTF8.GetString(parts[part]);
        parts[part] = kind == "utf16"
            ? [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(xml)]
            : Encoding.UTF8.GetBytes(kind switch
            {
                "deep" => Inside(xml, Nested(100)),
                "tag" => OnRoot(xml, $"xmlns:pad=\"{new string('a', Over)}\""),
                "text" => Inside(xml, $"<pad>{new string('a', Over)}</pad>"),
                // Comments, CDATA and instructions may hold '<', so the distance between two of them does not bound these.
                "comment" => Inside(xml, $"<!--{new string('<', Over)}-->"),
                "cdata" => Inside(xml, $"<pad><![CDATA[{new string('<', Over)}]]></pad>"),
                _ => Inside(xml, $"<?pad {new string('<', Over)}?>"),
            });

        AssertDamaged(ZipBytes(parts));
    }

    // The relationship reader of the framework puts a part in pieces together, under names that no check by ".rels" sees.
    [Fact]
    public void A_part_stored_in_pieces_is_damaged()
    {
        var parts = Parts(Cell, "<si><t>a</t></si>");
        var rels = parts["_rels/.rels"];
        parts.Remove("_rels/.rels");
        parts["_rels/.rels/[0].piece"] = rels[..100];
        parts["_rels/.rels/[1].last.piece"] = rels[100..];

        AssertDamaged(Zip(parts));
    }

    [Fact]
    public void Too_many_relationships_in_all_files_together_are_damaged()
    {
        var parts = Parts(Cell, "<si><t>a</t></si>");
        parts["xl/_rels/a.xml.rels"] = Many(26_000);
        parts["xl/_rels/b.xml.rels"] = Many(26_000);

        AssertDamaged(Zip(parts));

        static string Many(int count) =>
            Relationships([.. Enumerable.Range(1, count).Select(id => Relationship($"r{id}", "chartsheet", "a.xml"))]);
    }

    [Fact]
    public void Too_many_different_names_are_damaged()
    {
        var names = string.Concat(Enumerable.Range(1, 11_000).Select(number => $"<n{number}/>"));
        var parts = Parts(Cell, "<si><t>a</t></si>");
        parts[SheetPart] = Inside(parts[SheetPart], names);

        AssertDamaged(Zip(parts));
    }

    // Text that only looks like the end of a comment or instruction must not end the count of one.
    [Theory]
    [InlineData("<!-->", "-->")]
    [InlineData("<a><![CDATA[<?]]></a><!--?>", "-->")]
    public void A_long_comment_is_refused_before_it_is_built(string start, string end)
    {
        var parts = Parts(Cell, "<si><t>a</t></si>");
        parts[SheetPart] = Inside(parts[SheetPart], start + new string('<', 10_000_000) + end);
        var content = Zip(parts);

        var (result, allocated) = Measured(content);

        Assert.True(allocated < 15L * 1024 * 1024, $"Reading {content.Length} bytes allocated {allocated >> 20} MB.");
        Assert.False(result.IsSuccess);
    }

    [Theory]
    [InlineData("nested")]
    [InlineData("attributes")]
    [InlineData("escapes")]
    public void A_tiny_file_is_refused_without_much_memory(string kind)
    {
        var parts = Parts(Cell, "<si><t>a</t></si>");
        switch (kind)
        {
            case "nested":
                parts[SheetPart] = Inside(parts[SheetPart], Nested(1_000_000));
                break;
            case "attributes":
                parts[SheetPart] = Inside(parts[SheetPart], "<a" + Repeat(" a=\"\"", 1_000_000) + "/>");
                break;
            default:
                parts["xl/sharedStrings.xml"] = $"<sst xmlns=\"{Main}\"><si><t>{Repeat("_x0041_", 1_000_000)}</t></si></sst>";
                break;
        }

        var content = Zip(parts);

        var (result, allocated) = Measured(content);

        Assert.True(allocated < MemoryBound, $"Reading {content.Length} bytes allocated {allocated >> 20} MB.");
        Assert.False(result.IsSuccess);
    }

    // Each run is small, and together they make one text of megabytes, of which 1,024 characters are kept.
    [Fact]
    public void A_text_of_very_many_runs_is_read_without_building_it_whole()
    {
        var run = $"<r><t>{Repeat("_x0041_", 10)}</t></r>";
        var content = Book(Cell, $"<si>{Repeat(run, 100_000)}</si>");

        var (result, allocated) = Measured(content);

        Assert.True(allocated < MemoryBound, $"Reading {content.Length} bytes allocated {allocated >> 20} MB.");
        Assert.Equal(WorkbookReader.MaxTextLength, Assert.Single(result.Value.Rows).Cells[1].Text.Length);
    }

    [Fact]
    public void Parts_at_the_limits_are_read()
    {
        var parts = Parts(Cell, $"<si><t>{new string('a', 250 * 1024)}</t></si>");
        // The sheet's own elements are three deep (worksheet, sheetData, row), so 61 more make 64.
        parts[SheetPart] = OnRoot(parts[SheetPart], $"xmlns:pad=\"{new string('a', 250 * 1024)}\"")
            .Replace("</row>", Nested(61) + "</row>", StringComparison.Ordinal);
        parts["xl/workbook.xml"] = Inside(parts["xl/workbook.xml"], $"<!--{new string('<', 250 * 1024)}-->");
        parts["xl/_rels/a.xml.rels"] = Relationships(
            [.. Enumerable.Range(1, 49_000).Select(id => Relationship($"r{id}", "chartsheet", "a.xml"))]);

        var result = WorkbookReader.Read(Zip(parts));

        Assert.True(result.IsSuccess, result.IsSuccess ? "" : result.Error.Code);
        Assert.Single(result.Value.Rows);
    }

    private static (CoreSuite.SharedKernel.Result<SheetContent> Result, long Allocated) Measured(byte[] content)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = WorkbookReader.Read(content);
        return (result, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void AssertDamaged(byte[] content)
    {
        var result = WorkbookReader.Read(content);

        Assert.False(result.IsSuccess, "The file was accepted.");
        Assert.Equal("import_damaged", result.Error.Code);
    }
}
