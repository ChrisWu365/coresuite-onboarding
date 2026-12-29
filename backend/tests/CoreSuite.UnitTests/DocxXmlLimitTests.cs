using System.IO.Compression;
using System.Text;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Features.Documents;
using static CoreSuite.UnitTests.DocxFixtures;
using static CoreSuite.UnitTests.XmlPadding;

namespace CoreSuite.UnitTests;

/// <summary>The same limits for a Word upload: every part the API parses is checked first.</summary>
public class DocxXmlLimitTests
{
    private const string Corrupt = "The file is not a valid Word document.";
    private const int Over = (1024 * 1024) + 10;

    private static readonly string[] Checked =
        ["[Content_Types].xml", "_rels/.rels", "word/_rels/document.xml.rels", "word/document.xml", "word/header1.xml", "word/footer1.xml"];

    public static TheoryData<string, string> Hostile()
    {
        var data = new TheoryData<string, string>();
        foreach (var part in Checked)
        {
            foreach (var kind in new[] { "deep", "tag", "text", "cdata", "utf16" })
            {
                data.Add(part, kind);
            }
        }

        return data;
    }

    private static byte[] Changed(string part, Func<byte[], byte[]> change)
    {
        using var stream = new MemoryStream();
        stream.Write(Docx(Mandatory, header: Runs("head"), footer: Runs("foot")));
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var old = zip.GetEntry(part)!;
            using var content = new MemoryStream();
            using (var source = old.Open())
            {
                source.CopyTo(content);
            }

            old.Delete();
            using var target = zip.CreateEntry(part).Open();
            target.Write(change(content.ToArray()));
        }

        return stream.ToArray();
    }

    private static byte[] Changed(string part, Func<string, string> change) =>
        Changed(part, bytes => Encoding.UTF8.GetBytes(change(Encoding.UTF8.GetString(bytes))));

    private static string? Problem(byte[] content) => DocxUploadRules.PackageProblem(new MemoryStream(content));

    [Theory]
    [MemberData(nameof(Hostile))]
    public void A_hostile_part_is_refused(string part, string kind)
    {
        var content = kind == "utf16"
            ? Changed(part, (byte[] bytes) => [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(Encoding.UTF8.GetString(bytes))])
            : Changed(part, (string xml) => kind switch
            {
                "deep" => Inside(xml, Nested(300)),
                "tag" => OnRoot(xml, $"xmlns:pad=\"{new string('a', Over)}\""),
                "text" => Inside(xml, $"<pad>{new string('a', Over)}</pad>"),
                _ => Inside(xml, $"<pad><![CDATA[{new string('<', Over)}]]></pad>"),
            });

        Assert.Equal(Corrupt, Problem(content));
    }

    [Fact]
    public void A_part_stored_in_pieces_is_refused()
    {
        using var stream = new MemoryStream();
        stream.Write(Docx(Mandatory));
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            using var piece = zip.CreateEntry("word/_rels/a.xml.rels/[0].last.piece").Open();
            piece.Write("<a/>"u8);
        }

        Assert.Equal(Corrupt, Problem(stream.ToArray()));
    }

    // The library builds a tree of a part: a flat body of very many elements costs memory like a deep one.
    [Fact]
    public void A_part_with_too_many_elements_is_refused()
    {
        var content = Changed("word/document.xml", (string xml) => Inside(xml, Repeat("<w:p/>", 500_001)));

        Assert.Equal(Corrupt, Problem(content));
    }

    // A file stored before these limits is read again when an agreement is made.
    [Fact]
    public void A_stored_file_with_a_deeply_nested_part_is_unreadable()
    {
        var content = Changed("word/document.xml", (string xml) => Inside(xml, Nested(300)));

        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.ReadTokens(new MemoryStream(content)));
    }

    [Fact]
    public void Deeply_nested_tables_and_a_long_text_are_accepted()
    {
        var body = Runs(new string('a', 500 * 1024));
        for (var level = 0; level < 60; level++)
        {
            body = Table(body);
        }

        var content = Docx(body + Mandatory);

        Assert.Null(Problem(content));
        Assert.Equal(3, DocxTemplate.ReadTokens(new MemoryStream(content)).Count);
    }
}
