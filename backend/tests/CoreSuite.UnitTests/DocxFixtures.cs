using System.IO.Compression;
using System.Text;

namespace CoreSuite.UnitTests;

/// <summary>Builds small Word packages by hand, so a test controls exactly how Word would have split the runs.</summary>
internal static class DocxFixtures
{
    public const string MainType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";

    public const string MacroMainType = "application/vnd.ms-word.document.macroEnabled.main+xml";

    private const string W = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" "
        + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";

    /// <summary>One run; <paramref name="properties"/> is the inside of <c>w:rPr</c> (for example <c>&lt;w:b/&gt;</c>).</summary>
    public static string Run(string text, string properties = "") =>
        $"<w:r>{(properties.Length > 0 ? $"<w:rPr>{properties}</w:rPr>" : string.Empty)}<w:t xml:space=\"preserve\">{Escape(text)}</w:t></w:r>";

    public static string Paragraph(params string[] content) => $"<w:p>{string.Concat(content)}</w:p>";

    /// <summary>A paragraph of plain runs, one per argument.</summary>
    public static string Runs(params string[] texts) => Paragraph(texts.Select(text => Run(text)).ToArray());

    public static string Table(string cellContent) => $"<w:tbl><w:tr><w:tc>{cellContent}</w:tc></w:tr></w:tbl>";

    /// <summary>The three mandatory tags, each in a run of its own.</summary>
    public static string Mandatory => Paragraph(Run("{{legal_full_name}} "), Run("{{ job_role }} "), Run("{{hourly_rate}}"));

    public static byte[] Docx(string body, string? header = null, string? footer = null, string mainType = MainType, bool vba = false, string? relationship = null)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "[Content_Types].xml", ContentTypes(mainType, header is not null, footer is not null));
            Add(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
            var references = (header is null ? string.Empty : "<w:headerReference w:type=\"default\" r:id=\"rIdH\"/>")
                + (footer is null ? string.Empty : "<w:footerReference w:type=\"default\" r:id=\"rIdF\"/>");
            Add(zip, "word/document.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><w:document {W}><w:body>{body}<w:sectPr>{references}</w:sectPr></w:body></w:document>");
            Add(zip, "word/_rels/document.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                + (header is null ? string.Empty : "<Relationship Id=\"rIdH\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/header\" Target=\"header1.xml\"/>")
                + (footer is null ? string.Empty : "<Relationship Id=\"rIdF\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer\" Target=\"footer1.xml\"/>")
                + relationship
                + "</Relationships>");
            if (header is not null)
            {
                Add(zip, "word/header1.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><w:hdr {W}>{header}</w:hdr>");
            }

            if (footer is not null)
            {
                Add(zip, "word/footer1.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><w:ftr {W}>{footer}</w:ftr>");
            }

            if (vba)
            {
                Add(zip, "word/vbaProject.bin", "not really a macro");
            }
        }

        return stream.ToArray();
    }

    /// <summary>A valid package whose only extras are <paramref name="extraEntries"/> empty files (the entry-count guard).</summary>
    public static byte[] WithEntries(int extraEntries)
    {
        using var stream = new MemoryStream();
        stream.Write(Docx(Mandatory));
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            for (var index = 0; index < extraEntries; index++)
            {
                zip.CreateEntry($"extra/{index}.txt");
            }
        }

        return stream.ToArray();
    }

    /// <summary>A valid package plus one entry that unpacks to <paramref name="unpackedBytes"/> zero bytes (tiny when compressed).</summary>
    public static byte[] WithUnpackedEntry(long unpackedBytes)
    {
        using var stream = new MemoryStream();
        stream.Write(Docx(Mandatory));
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        using (var entry = zip.CreateEntry("word/media/bomb.bin", CompressionLevel.SmallestSize).Open())
        {
            var block = new byte[1024 * 1024];
            for (long written = 0; written < unpackedBytes; written += block.Length)
            {
                entry.Write(block, 0, (int)Math.Min(block.Length, unpackedBytes - written));
            }
        }

        return stream.ToArray();
    }

    private static string ContentTypes(string mainType, bool header, bool footer) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
        + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
        + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
        + $"<Override PartName=\"/word/document.xml\" ContentType=\"{mainType}\"/>"
        + (header ? "<Override PartName=\"/word/header1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml\"/>" : string.Empty)
        + (footer ? "<Override PartName=\"/word/footer1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml\"/>" : string.Empty)
        + "</Types>";

    private static void Add(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private static string Escape(string text) => text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal);
}
