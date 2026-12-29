using System.IO.Compression;
using System.Security;
using System.Text;

namespace CoreSuite.UnitTests;

/// <summary>Writes small <c>.xlsx</c> packages part by part, so a test can also write a broken or hostile one.</summary>
internal static class ImportWorkbooks
{
    public const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    public const string Rels = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    public const string WorkbookType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";
    public const string SheetPart = "xl/worksheets/sheet1.xml";

    public static string Sheet(string rows) => $"<worksheet xmlns=\"{Main}\"><sheetData>{rows}</sheetData></worksheet>";

    /// <summary>A row of inline-string cells starting in column A; a <c>null</c> leaves the cell out.</summary>
    public static string Row(int number, params string?[] values) =>
        $"<row r=\"{number}\">{string.Concat(values.Select((value, index) => value is null ? "" : Text($"{Letters(index + 1)}{number}", value)))}</row>";

    public static string Text(string reference, string value) =>
        $"<c r=\"{reference}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(value)}</t></is></c>";

    public static string Letters(int column) =>
        column <= 26 ? ((char)('A' + column - 1)).ToString() : Letters((column - 1) / 26) + Letters(((column - 1) % 26) + 1);

    public static string Workbook(string sheets = "<sheet name=\"Employees\" sheetId=\"1\" r:id=\"rId1\"/>", string properties = "") =>
        $"<workbook xmlns=\"{Main}\" xmlns:r=\"{Rels}\">{properties}<sheets>{sheets}</sheets></workbook>";

    public static string Relationship(string id, string kind, string target) =>
        $"<Relationship Id=\"{id}\" Type=\"{Rels}/{kind}\" Target=\"{target}\"/>";

    public static string Relationships(params string[] relationships) =>
        $"<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">{string.Concat(relationships)}</Relationships>";

    /// <summary>The parts of a plain workbook with one sheet; a test changes, adds or removes entries.</summary>
    public static Dictionary<string, string> Parts(string sheetRows, string? sharedStrings = null)
    {
        var types = "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
            + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
            + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
            + $"<Override PartName=\"/xl/workbook.xml\" ContentType=\"{WorkbookType}\"/>"
            + Override("/" + SheetPart, "worksheet")
            + (sharedStrings is null ? "" : Override("/xl/sharedStrings.xml", "sharedStrings"))
            + "</Types>";
        var parts = new Dictionary<string, string>
        {
            ["[Content_Types].xml"] = types,
            ["_rels/.rels"] = Relationships(Relationship("rId1", "officeDocument", "xl/workbook.xml")),
            ["xl/workbook.xml"] = Workbook(),
            ["xl/_rels/workbook.xml.rels"] = sharedStrings is null
                ? Relationships(Relationship("rId1", "worksheet", "worksheets/sheet1.xml"))
                : Relationships(
                    Relationship("rId1", "worksheet", "worksheets/sheet1.xml"), Relationship("rId2", "sharedStrings", "sharedStrings.xml")),
            [SheetPart] = Sheet(sheetRows),
        };
        if (sharedStrings is not null)
        {
            parts["xl/sharedStrings.xml"] = $"<sst xmlns=\"{Main}\">{sharedStrings}</sst>";
        }

        return parts;
    }

    private static string Override(string part, string kind) =>
        $"<Override PartName=\"{part}\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.{kind}+xml\"/>";

    public static byte[] Zip(IReadOnlyDictionary<string, string> parts) =>
        ZipBytes(parts.ToDictionary(part => part.Key, part => Encoding.UTF8.GetBytes(part.Value)));

    public static byte[] ZipBytes(IReadOnlyDictionary<string, byte[]> parts)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in parts)
            {
                using var entry = archive.CreateEntry(name, CompressionLevel.Fastest).Open();
                entry.Write(content);
            }
        }

        return stream.ToArray();
    }

    public static byte[] Book(string sheetRows, string? sharedStrings = null) => Zip(Parts(sheetRows, sharedStrings));
}
