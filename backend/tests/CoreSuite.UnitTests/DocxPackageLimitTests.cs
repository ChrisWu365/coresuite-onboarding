using System.Text;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Features.Documents;
using static CoreSuite.UnitTests.DocxFixtures;
using static CoreSuite.UnitTests.ManyPartDocx;

namespace CoreSuite.UnitTests;

/// <summary>The limits over all parsed parts of one Word file together, and packages the library cannot follow.</summary>
public class DocxPackageLimitTests
{
    private const string Corrupt = "The file is not a valid Word document.";

    private static string? Problem(byte[] content) => DocxUploadRules.PackageProblem(new MemoryStream(content));

    private static void AssertRefused(byte[] content)
    {
        Assert.Equal(Corrupt, Problem(content));
        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.ReadTokens(new MemoryStream(content)));
        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.Merge(new MemoryStream(content), MergeTags.Sample));
    }

    [Fact]
    public void Elements_are_counted_over_all_headers_together()
    {
        var paragraphs = string.Concat(Enumerable.Repeat("<w:p/>", (XmlLimits.Word.MaxElements / 10) + 1));

        AssertRefused(WithHeaders(Mandatory, Enumerable.Repeat(paragraphs, 10).ToArray()));
    }

    [Fact]
    public void Unpacked_bytes_are_counted_over_all_parsed_parts_together()
    {
        // Each part and each text is small enough on its own.
        var text = Runs(new string('a', 1_000_000));
        var part = string.Concat(Enumerable.Repeat(text, 2));

        AssertRefused(WithHeaders(Mandatory + part, Enumerable.Repeat(part, 5).ToArray()));
    }

    // Every tag and broken pair is held as a token and merged with a value, so their number is bounded over the whole file.
    [Fact]
    public void More_than_ten_thousand_tags_over_the_whole_file_are_unreadable()
    {
        static string Tags(int count) => Runs(string.Concat(Enumerable.Repeat("{{job_role}}", count)));
        var atTheLimit = Docx(Tags(6_000), header: Tags(4_000));
        var over = Docx(Tags(6_000), header: Tags(4_001));

        Assert.Equal(10_000, DocxTemplate.ReadTokens(new MemoryStream(atTheLimit)).Count);
        Assert.NotEmpty(DocxTemplate.Merge(new MemoryStream(atTheLimit), MergeTags.Sample));
        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.ReadTokens(new MemoryStream(over)));
        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.Merge(new MemoryStream(over), MergeTags.Sample));
    }

    [Fact]
    public void A_header_that_many_relationships_point_to_is_read_once()
    {
        var content = WithHeaders(Mandatory, [Runs("{{job_role}}")], references: 200);

        Assert.Null(Problem(content));
        Assert.Equal(4, DocxTemplate.ReadTokens(new MemoryStream(content)).Count);
    }

    // 100 pages of about 40 formatted paragraphs, a fifth of them table cells: a long agreement as Word writes it.
    [Fact]
    public void A_contract_of_a_hundred_pages_stays_far_below_the_limits()
    {
        const string Format = "<w:rFonts w:ascii=\"Calibri\" w:hAnsi=\"Calibri\"/><w:sz w:val=\"22\"/><w:szCs w:val=\"22\"/>";
        var properties = "<w:pPr><w:pStyle w:val=\"BodyText\"/><w:spacing w:before=\"0\" w:after=\"120\"/><w:jc w:val=\"both\"/></w:pPr>";
        var paragraph = Paragraph(properties, Run("The employee will perform the duties ", Format), Run("set out in this agreement", Format), Run(" with care.", Format));
        var cell = $"<w:tc><w:tcPr><w:tcW w:w=\"2400\" w:type=\"dxa\"/></w:tcPr>{paragraph}</w:tc>";
        var row = $"<w:tr>{cell}{cell}{cell}{cell}</w:tr>";
        var page = string.Concat(Enumerable.Repeat(paragraph, 32)) + $"<w:tbl>{row}{row}</w:tbl>";
        var body = Mandatory + string.Concat(Enumerable.Repeat(page, 100));
        var content = Docx(body, header: Runs("Employment agreement"), footer: Runs("Initials"));
        var elements = body.Split('<').Count(part => part.Length > 0 && part[0] != '/');

        Assert.True(elements * 2 < XmlLimits.Word.MaxElements, $"{elements} elements");
        Assert.True(Encoding.UTF8.GetByteCount(body) * 2 < XmlLimits.Word.MaxBytes, $"{body.Length} bytes");
        Assert.Null(Problem(content));
        Assert.Equal(3, DocxTemplate.ReadTokens(new MemoryStream(content)).Count);
        Assert.NotEmpty(DocxTemplate.Merge(new MemoryStream(content), MergeTags.Sample));
    }

    [Theory]
    [InlineData("word/_rels/document.xml.rels", "http://[")]
    [InlineData("_rels/.rels", "http://[")]
    [InlineData("word/_rels/document.xml.rels", "[")]
    [InlineData("word/_rels/document.xml.rels", "_rels/document.xml.rels")]
    [InlineData("_rels/.rels", "_rels/.rels")]
    public void A_relationship_the_library_cannot_follow_makes_the_file_unreadable_not_an_unhandled_error(string relationships, string target)
    {
        var content = ManyPartDocx.WithRelationship(Docx(Mandatory), relationships, target);

        // The upload rules leave the report to the reader of the tags, as for a relationship to a missing part.
        Assert.Null(Problem(content));
        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.ReadTokens(new MemoryStream(content)));
        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.ReadText(new MemoryStream(content)));
        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.Merge(new MemoryStream(content), MergeTags.Sample));
        Assert.False(SampleDocument.IsMarked(new MemoryStream(content)));
    }
}
