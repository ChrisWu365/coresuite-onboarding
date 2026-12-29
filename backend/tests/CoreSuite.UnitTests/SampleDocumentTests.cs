using System.IO.Compression;
using System.Text;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Features.ContractTemplates.CreateContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.GetContractTemplateSample;
using CoreSuite.Modules.Hr.Features.ContractTemplates.PreviewContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.PublishContractTemplateVersion;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.HsDocuments.GetHsDocumentSample;
using CoreSuite.Modules.Hr.Features.HsDocuments.PublishHsVersion;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.AspNetCore.Http;
using static CoreSuite.UnitTests.DocxFixtures;

namespace CoreSuite.UnitTests;

/// <summary>The two downloadable sample files and the guard that stops an unedited sample from being uploaded (slice 20).</summary>
public class SampleDocumentTests
{
    private const string Refusal = "This document still contains the sample wording. Replace the sample text, then upload it again.";

    private static FormFile AsFile(byte[] content) => new(new MemoryStream(content), 0, content.Length, "file", "agreement.docx")
    {
        Headers = new HeaderDictionary(),
        ContentType = DocxUploadRules.ContentType,
    };

    private static readonly OfficeParsing Parsing = new(TimeSpan.FromMinutes(1));

    private static List<string> PublishErrors(byte[] content) =>
        new PublishContractTemplateVersionValidator(Parsing).ValidateAsync(new PublishContractTemplateVersionRequest { File = AsFile(content) })
            .GetAwaiter().GetResult()
            .Errors.Select(failure => failure.ErrorMessage).ToList();

    private static string Text(byte[] docx, Func<MainDocumentPart, IEnumerable<string>> parts)
    {
        using var document = WordprocessingDocument.Open(new MemoryStream(docx), isEditable: false);
        return string.Concat(parts(document.MainDocumentPart!));
    }

    [Fact]
    [Trait("AC", "AC-20.5")]
    [Trait("AC", "AC-20.6")]
    public void The_contract_sample_is_a_valid_template_that_uses_every_whitelisted_tag_and_no_other()
    {
        var sample = ContractSample.Build();

        using var package = new MemoryStream(sample);
        Assert.Null(DocxUploadRules.PackageProblem(package));
        package.Position = 0;
        var tokens = DocxTemplate.ReadTokens(package);
        Assert.Null(MergeTags.Check(tokens));
        Assert.Equal(MergeTags.Whitelist.Order(), tokens.Select(token => token.Name).Distinct().Order());
        Assert.All(MergeTags.Mandatory, tag => Assert.Contains(tokens, token => token.Name == tag));
    }

    [Fact]
    [Trait("AC", "AC-20.5")]
    public void The_contract_sample_names_its_sections_with_placeholders_instead_of_clauses()
    {
        var text = Text(ContractSample.Build(), main => main.Document!.Body!.Descendants<DocumentFormat.OpenXml.Wordprocessing.Text>().Select(run => run.Text + "\n"));

        foreach (var heading in new[] { "Parties", "Role and duties", "Place and hours of work", "Wages", "Employment relationship problems", "Employee protection provision", "Conditions of the offer", "Termination" })
        {
            Assert.Contains(heading, text, StringComparison.Ordinal);
        }

        Assert.Contains("[", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-49.6")]
    public void The_contract_sample_asks_for_the_conditions_of_the_offer_under_their_heading()
    {
        using var package = new MemoryStream(ContractSample.Build());
        var paragraphs = DocxTemplate.ReadText(package).ToList();

        var placeholder = paragraphs[paragraphs.IndexOf("Conditions of the offer") + 1];
        Assert.Equal(
            "[State each condition of the offer, such as the right to work and the H&S induction, and what happens when one is not met.]",
            placeholder);
    }

    [Fact]
    [Trait("AC", "AC-20.8")]
    public void The_hs_sample_is_a_valid_word_document_with_the_induction_headings()
    {
        var sample = HsSample.Build();

        using var package = new MemoryStream(sample);
        Assert.Null(DocxUploadRules.PackageProblem(package));
        var text = Text(sample, main => main.Document!.Body!.Descendants<DocumentFormat.OpenXml.Wordprocessing.Text>().Select(run => run.Text + "\n"));
        foreach (var heading in new[] { "Site overview", "Hazards and controls", "Emergency procedures", "Personal protective equipment", "Incident reporting", "Worker responsibilities" })
        {
            Assert.Contains(heading, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("AC", "AC-20.5")]
    [Trait("AC", "AC-20.8")]
    public void Both_samples_carry_the_marker_in_the_first_paragraph_and_in_the_header()
    {
        foreach (var sample in new[] { ContractSample.Build(), HsSample.Build() })
        {
            using var package = new MemoryStream(sample);
            var paragraphs = DocxTemplate.ReadText(package);
            Assert.Contains(SampleDocument.Stem, paragraphs[0], StringComparison.Ordinal);
            var header = Text(sample, main => main.HeaderParts.Select(part => part.Header!.InnerText));
            Assert.Contains(SampleDocument.Stem, header, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("AC", "AC-20.7")]
    [Trait("AC", "AC-20.8")]
    public void The_marker_is_found_in_the_body_a_table_a_header_a_footer_and_across_split_runs()
    {
        var marker = SampleDocument.Stem + " not legal advice.";
        var cases = new[]
        {
            Docx(Mandatory + Paragraph(Run(marker))),
            Docx(Mandatory + Table(Paragraph(Run(marker)))),
            Docx(Mandatory, header: Paragraph(Run(marker))),
            Docx(Mandatory, footer: Paragraph(Run(marker))),
            // Word splits text wherever formatting changes: "SAMPLE" bold, " ONLY:" plain.
            Docx(Mandatory + Runs("SAM", "PLE ON", "LY: not legal advice.")),
        };

        foreach (var content in cases)
        {
            using var stream = new MemoryStream(content);
            Assert.True(SampleDocument.IsMarked(stream));
            Assert.Equal([Refusal], PublishErrors(content));
        }
    }

    [Fact]
    [Trait("AC", "AC-20.7")]
    public void A_document_without_the_marker_passes_and_the_guard_does_not_match_a_different_case()
    {
        foreach (var content in new[] { Docx(Mandatory), Docx(Mandatory + Runs("a sample only: reminder")) })
        {
            using var stream = new MemoryStream(content);
            Assert.False(SampleDocument.IsMarked(stream));
            Assert.Empty(PublishErrors(content));
        }
    }

    [Fact]
    [Trait("AC", "AC-20.7")]
    public async Task Create_and_new_version_refuse_the_sample_but_preview_accepts_it()
    {
        var sample = ContractSample.Build();

        var create = await new CreateContractTemplateValidator(Parsing).ValidateAsync(new CreateContractTemplateRequest { Title = "T", File = AsFile(sample) });
        var preview = await new PreviewContractTemplateValidator(Parsing).ValidateAsync(new PreviewContractTemplateRequest { File = AsFile(sample) });

        Assert.Equal([Refusal], create.Errors.Select(failure => failure.ErrorMessage));
        Assert.Equal([Refusal], PublishErrors(sample));
        Assert.True(preview.IsValid);
    }

    [Fact]
    [Trait("AC", "AC-20.8")]
    public async Task The_hs_upload_rules_refuse_a_marked_docx_but_not_a_plain_one()
    {
        var refused = await new PublishHsVersionValidator(Parsing).ValidateAsync(new PublishHsVersionRequest { File = AsFile(HsSample.Build()) });
        var plain = await new PublishHsVersionValidator(Parsing).ValidateAsync(new PublishHsVersionRequest { File = AsFile(Docx(Mandatory)) });

        Assert.Equal([Refusal], refused.Errors.Select(failure => failure.ErrorMessage));
        Assert.True(plain.IsValid);
    }

    /// <summary>The sample with the content type of its main part (a Default of "xml", as the SDK writes it) replaced.</summary>
    private static byte[] WithMainType(string mainType)
    {
        using var stream = new MemoryStream();
        stream.Write(ContractSample.Build());
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = zip.GetEntry("[Content_Types].xml")!;
            string xml;
            using (var reader = new StreamReader(entry.Open()))
            {
                xml = reader.ReadToEnd();
            }

            entry.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("[Content_Types].xml").Open(), new UTF8Encoding(false));
            writer.Write(xml.Replace(DocxUploadRules.MainPartType, mainType, StringComparison.Ordinal));
        }

        return stream.ToArray();
    }

    [Theory]
    [Trait("AC", "AC-20.5")]
    [InlineData(DocxFixtures.MacroMainType, "Macro-enabled Word files are not accepted; save the template as a plain .docx.")]
    [InlineData("application/xml", "File must be a Word document (.docx).")]
    public void A_main_part_typed_by_the_xml_default_is_judged_by_that_type_like_an_override(string mainType, string expected)
    {
        using var stream = new MemoryStream(WithMainType(mainType));

        Assert.Equal(expected, DocxUploadRules.PackageProblem(stream));
    }

    [Fact]
    [Trait("AC", "AC-20.7")]
    public void A_relationship_to_a_missing_part_is_unreadable_not_an_unhandled_error_and_is_not_marked()
    {
        var dangling = Docx(Mandatory, relationship: "<Relationship Id=\"rIdI\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"media/gone.png\"/>");

        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.ReadText(new MemoryStream(dangling)));
        Assert.Throws<DocxUnreadableException>(() => DocxTemplate.ReadTokens(new MemoryStream(dangling)));
        Assert.False(SampleDocument.IsMarked(new MemoryStream(dangling)));
    }
}
