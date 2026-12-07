using CoreSuite.Modules.Hr.ContractTemplates;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using static CoreSuite.UnitTests.DocxFixtures;

namespace CoreSuite.UnitTests;

/// <summary>Reading and merging tags in Word files, where Word has split them across runs.</summary>
public class DocxTemplateTests
{
    private static string[] Names(byte[] docx)
    {
        using var stream = new MemoryStream(docx);
        return DocxTemplate.ReadTokens(stream).Select(token => token.Name).ToArray();
    }

    private static byte[] Merge(byte[] docx, IReadOnlyDictionary<string, string>? values = null)
    {
        using var stream = new MemoryStream(docx);
        return DocxTemplate.Merge(stream, values ?? MergeTags.Sample);
    }

    /// <summary>The text of every paragraph of the body, headers and footers, one string each.</summary>
    private static List<string> Paragraphs(byte[] docx)
    {
        using var stream = new MemoryStream(docx);
        using var document = WordprocessingDocument.Open(stream, false);
        var main = document.MainDocumentPart!;
        var roots = new List<DocumentFormat.OpenXml.OpenXmlElement> { main.Document! };
        roots.AddRange(main.HeaderParts.Select(part => part.Header!).Cast<DocumentFormat.OpenXml.OpenXmlElement>());
        roots.AddRange(main.FooterParts.Select(part => part.Footer!).Cast<DocumentFormat.OpenXml.OpenXmlElement>());
        return roots.SelectMany(root => root.Descendants<Paragraph>()).Select(p => string.Concat(p.Descendants<Text>().Select(t => t.Text))).ToList();
    }

    [Fact]
    [Trait("AC", "AC-12.5")]
    public void A_tag_split_over_several_runs_is_read_as_one_tag()
    {
        var docx = Docx(Runs("Name: {{legal_", "full_", "name}} and {{ job", "_role }}", "{{hourly_rate}}"));

        Assert.Equal(["legal_full_name", "job_role", "hourly_rate"], Names(docx));
    }

    [Fact]
    [Trait("AC", "AC-12.5")]
    public void Spell_check_and_revision_markup_inside_the_braces_do_not_hide_the_tag()
    {
        var body = Paragraph(
            Run("{{legal_"), "<w:proofErr w:type=\"spellStart\"/>", Run("full"), "<w:proofErr w:type=\"spellEnd\"/>",
            "<w:bookmarkStart w:id=\"1\" w:name=\"b\"/>", $"<w:ins w:id=\"2\" w:author=\"a\">{Run("_name")}</w:ins>", Run("}}"),
            Run("{{job_role}}"), Run("{{hourly_rate}}"));

        Assert.Equal(["legal_full_name", "job_role", "hourly_rate"], Names(Docx(body)));
    }

    [Fact]
    [Trait("AC", "AC-12.5")]
    public void Deleted_text_is_not_part_of_the_visible_tag()
    {
        var body = Paragraph(Run("{{job_"), "<w:del w:id=\"3\" w:author=\"a\"><w:r><w:delText>junk</w:delText></w:r></w:del>", Run("role}}"));

        Assert.Equal(["job_role"], Names(Docx(body)));
    }

    [Fact]
    [Trait("AC", "AC-12.5")]
    public void Tags_in_tables_headers_and_footers_are_read()
    {
        var docx = Docx(
            Table(Runs("{{legal_", "full_name}}")),
            header: Runs("{{job", "_role}}"),
            footer: Runs("{{ start_date", " }}"));

        Assert.Equal(["job_role", "legal_full_name", "start_date"], Names(docx).Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-12.7")]
    public void A_tag_spread_over_two_paragraphs_is_malformed()
    {
        var tokens = ReadTokens(Docx(Runs("{{job_") + Runs("role}}")));

        Assert.Equal([TagProblem.Unclosed, TagProblem.Stray], tokens.Select(token => token.Problem));
    }

    [Fact]
    [Trait("AC", "AC-12.5")]
    public void Merge_writes_a_split_tag_into_its_first_run_and_keeps_that_runs_formatting()
    {
        var body = Paragraph(Run("Hi ", "<w:i/>"), Run("{{legal_", "<w:b/>"), Run("full_name", "<w:u w:val=\"single\"/>"), Run("}}!", "<w:i/>"), Run(" {{job_role}} {{hourly_rate}}"));

        var merged = Merge(Docx(body));

        Assert.Equal(["Hi Jane Sample Doe! Site Operator $23.50"], Paragraphs(merged));
        using var stream = new MemoryStream(merged);
        using var document = WordprocessingDocument.Open(stream, false);
        var runs = document.MainDocumentPart!.Document!.Descendants<Run>().ToList();
        Assert.NotNull(runs[1].RunProperties!.Bold);
        Assert.Equal("Jane Sample Doe", runs[1].GetFirstChild<Text>()!.Text);
        Assert.Equal("!", runs[3].GetFirstChild<Text>()!.Text);
    }

    [Fact]
    [Trait("AC", "AC-12.9")]
    public void Merge_replaces_tags_in_tables_headers_and_footers_and_keeps_spaces_at_the_edges()
    {
        var paragraphs = Paragraphs(Merge(Docx(Table(Runs("Name {{legal_", "full_name}}")) + Mandatory, header: Runs("Role: {{job_", "role}}"), footer: Runs("{{hourly_rate}} / {{ start_date }}"))));

        Assert.Contains("Name Jane Sample Doe", paragraphs);
        Assert.Contains("Role: Site Operator", paragraphs);
        Assert.Contains("$23.50 / 7 December 2026", paragraphs);
        Assert.DoesNotContain(paragraphs, text => text.Contains("{{", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-12.9")]
    public void Merge_leaves_the_input_untouched_and_a_file_without_tags_unchanged_in_text()
    {
        var original = Docx(Runs("No tags here, {single} braces only."));
        var copy = original.ToArray();

        var merged = Merge(original);

        Assert.Equal(copy, original);
        Assert.Equal(["No tags here, {single} braces only."], Paragraphs(merged));
    }

    [Fact]
    [Trait("AC", "AC-12.9")]
    public void Merge_refuses_a_tag_without_a_value_instead_of_leaving_it_in_the_agreement()
    {
        var docx = Docx(Runs("{{job_role}}"));

        var exception = Assert.Throws<InvalidOperationException>(() => Merge(docx, new Dictionary<string, string>()));

        Assert.Contains("job_role", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-12.7")]
    public void Merge_refuses_a_malformed_tag()
    {
        Assert.Throws<InvalidOperationException>(() => Merge(Docx(Runs("{{job_role"))));
    }

    [Theory]
    [Trait("AC", "AC-12.8")]
    [InlineData("not a zip at all")]
    [InlineData("")]
    public void A_file_that_is_not_a_package_is_unreadable(string text)
    {
        using var stream = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(text));

        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.ReadTokens(stream));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void A_package_whose_document_xml_is_broken_is_unreadable()
    {
        var broken = Docx("<w:p><w:r><w:t>unclosed</w:r></w:p>");

        using var stream = new MemoryStream(broken);

        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.ReadTokens(stream));
        Assert.Throws<DocxUnreadableException>(() => Merge(broken));
    }

    private static IReadOnlyList<TagToken> ReadTokens(byte[] docx)
    {
        using var stream = new MemoryStream(docx);
        return DocxTemplate.ReadTokens(stream);
    }
}
