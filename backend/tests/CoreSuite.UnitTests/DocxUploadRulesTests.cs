using System.Text;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.ContractTemplates.PublishContractTemplateVersion;
using Microsoft.AspNetCore.Http;
using static CoreSuite.UnitTests.DocxFixtures;

namespace CoreSuite.UnitTests;

/// <summary>The file rules of a contract template upload, checked through the validator that applies them.</summary>
public class DocxUploadRulesTests
{
    private static List<string> Errors(byte[] content, string fileName = "agreement.docx", string contentType = DocxUploadRules.ContentType)
    {
        var file = new FormFile(new MemoryStream(content), 0, content.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType,
        };
        return new PublishContractTemplateVersionValidator(new OfficeParsing(TimeSpan.FromMinutes(1))).ValidateAsync(new PublishContractTemplateVersionRequest { File = file })
            .GetAwaiter().GetResult()
            .Errors.Select(failure => failure.ErrorMessage).ToList();
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void A_plain_docx_is_accepted_whatever_the_case_of_its_extension()
    {
        Assert.Empty(Errors(Docx(Mandatory)));
        Assert.Empty(Errors(Docx(Mandatory), "AGREEMENT.DOCX"));
    }

    [Theory]
    [Trait("AC", "AC-12.8")]
    [InlineData("agreement.doc", DocxUploadRules.ContentType)]
    [InlineData("agreement.docm", DocxUploadRules.ContentType)]
    [InlineData("agreement.pdf", "application/pdf")]
    [InlineData("agreement.docx", "application/pdf")]
    [InlineData("agreement.docx", "application/octet-stream")]
    public void A_wrong_extension_or_content_type_is_refused(string fileName, string contentType)
    {
        Assert.Equal(["File must be a Word document (.docx)."], Errors(Docx(Mandatory), fileName, contentType));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void A_file_without_the_zip_signature_is_refused_even_with_the_right_name_and_type()
    {
        Assert.Equal(["File must be a Word document (.docx)."], Errors(Encoding.ASCII.GetBytes("%PDF-1.7 not a docx")));
        // An encrypted Word file is an OLE container, not a ZIP.
        Assert.Equal(["File must be a Word document (.docx)."], Errors([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 1, 2, 3]));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void An_empty_file_and_one_over_10_MB_are_refused()
    {
        Assert.Equal(["File is empty."], Errors([]));
        var big = new byte[(10 * 1024 * 1024) + 1];
        big[0] = 0x50;
        Assert.Equal(["File must be at most 10 MB."], Errors(big));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void A_corrupt_package_with_the_zip_signature_is_refused()
    {
        var truncated = Docx(Mandatory).AsSpan(0, 120).ToArray();
        var garbage = new byte[] { 0x50, 0x4B, 0x03, 0x04 }.Concat(Enumerable.Repeat((byte)0x7F, 300)).ToArray();

        Assert.Equal(["The file is not a valid Word document."], Errors(truncated));
        Assert.Equal(["The file is not a valid Word document."], Errors(garbage));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void A_macro_enabled_package_is_refused_by_its_main_part_type_and_by_a_macro_project()
    {
        var macros = new[] { "Macro-enabled Word files are not accepted; save the template as a plain .docx." };

        Assert.Equal(macros, Errors(Docx(Mandatory, mainType: MacroMainType)));
        Assert.Equal(macros, Errors(Docx(Mandatory, vba: true)));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void A_zip_that_is_not_a_word_package_is_refused()
    {
        using var stream = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(zip.CreateEntry("readme.txt").Open());
            writer.Write("hello");
        }

        Assert.Equal(["File must be a Word document (.docx)."], Errors(stream.ToArray()));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void More_than_1000_entries_is_refused_and_exactly_1000_is_not()
    {
        // The valid package already holds a few entries; the count is what the guard sees.
        var baseEntries = new System.IO.Compression.ZipArchive(new MemoryStream(Docx(Mandatory))).Entries.Count;

        Assert.Empty(Errors(WithEntries(DocxUploadRules.MaxEntries - baseEntries)));
        Assert.Equal(["The file is too large when unpacked."], Errors(WithEntries(DocxUploadRules.MaxEntries - baseEntries + 1)));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void An_archive_that_unpacks_to_more_than_50_MB_is_refused_though_it_is_tiny_on_disk()
    {
        var bomb = WithUnpackedEntry(DocxUploadRules.MaxUnpackedBytes + 1024);

        Assert.True(bomb.Length < 1024 * 1024, "The fixture must be small enough to pass the 10 MB upload limit.");
        Assert.Equal(["The file is too large when unpacked."], Errors(bomb));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void An_archive_just_under_the_unpacked_limit_is_accepted()
    {
        Assert.Empty(Errors(WithUnpackedEntry(40L * 1024 * 1024)));
    }

    private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";

    private static string External(string type, string target = "http://api/secret") =>
        $"<Relationship Id=\"rIdX\" Type=\"{RelNs}{type}\" Target=\"{target}\" TargetMode=\"External\"/>";

    [Theory]
    [Trait("AC", "AC-12.8")]
    [InlineData("image")]
    [InlineData("attachedTemplate")]
    [InlineData("oleObject")]
    public void An_external_relationship_other_than_a_hyperlink_is_refused(string type)
    {
        Assert.Equal(["Word document must not link to external content."], Errors(Docx(Mandatory, relationship: External(type))));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public void An_external_hyperlink_and_an_internal_image_are_accepted()
    {
        var internalImage = $"<Relationship Id=\"rIdI\" Type=\"{RelNs}image\" Target=\"media/image1.png\"/>";

        Assert.Empty(Errors(Docx(Mandatory, relationship: External("hyperlink", "https://example.com"))));
        Assert.Empty(Errors(Docx(Mandatory, relationship: internalImage)));
    }
}
