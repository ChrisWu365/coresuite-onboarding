using System.Globalization;
using System.IO.Compression;
using System.Text;
using static CoreSuite.UnitTests.DocxFixtures;

namespace CoreSuite.UnitTests;

/// <summary>A Word package with any number of header parts, and any number of relationships to each of them.</summary>
internal static class ManyPartDocx
{
    private const string Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static byte[] WithHeaders(string body, string[] headers, int references = 1)
    {
        using var stream = new MemoryStream();
        stream.Write(Docx(body, header: string.Empty));
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var types = new StringBuilder();
            var links = new StringBuilder();
            for (var part = 0; part < headers.Length; part++)
            {
                var name = $"extra{part}.xml";
                types.Append(CultureInfo.InvariantCulture, $"<Override PartName=\"/word/{name}\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.header+xml\"/>");
                for (var reference = 0; reference < references; reference++)
                {
                    links.Append(CultureInfo.InvariantCulture, $"<Relationship Id=\"rId{part}x{reference}\" Type=\"{Relationships}/header\" Target=\"{name}\"/>");
                }

                Write(zip, $"word/{name}", "<w:hdr xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">" + headers[part] + "</w:hdr>");
            }

            Change(zip, "[Content_Types].xml", "</Types>", types + "</Types>");
            Change(zip, "word/_rels/document.xml.rels", "</Relationships>", links + "</Relationships>");
        }

        return stream.ToArray();
    }

    /// <summary>The package with one more internal relationship in the relationship file <paramref name="relationships"/>.</summary>
    public static byte[] WithRelationship(byte[] docx, string relationships, string target)
    {
        using var stream = new MemoryStream();
        stream.Write(docx);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            Change(zip, relationships, "</Relationships>", $"<Relationship Id=\"rIdZ\" Type=\"{Relationships}/image\" Target=\"{target}\"/></Relationships>");
        }

        return stream.ToArray();
    }

    private static void Change(ZipArchive zip, string name, string old, string replacement)
    {
        string xml;
        var entry = zip.GetEntry(name)!;
        using (var reader = new StreamReader(entry.Open()))
        {
            xml = reader.ReadToEnd();
        }

        entry.Delete();
        Write(zip, name, xml.Replace(old, replacement, StringComparison.Ordinal));
    }

    private static void Write(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
