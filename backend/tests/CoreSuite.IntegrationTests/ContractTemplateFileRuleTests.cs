using System.Net;
using System.Text.Json;
using static CoreSuite.IntegrationTests.ContractTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What a template file must contain, checked on create, new version and preview alike; a refused upload stores nothing.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractTemplateFileRuleTests(ApiFactory factory)
{
    private static string Para(string text) => $"<w:p><w:r><w:t>{text}</w:t></w:r></w:p>";

    private async Task<string> FileErrorOnAllEndpointsAsync(byte[] content, string fileName = "t.docx", string contentType = DocxType)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateOkAsync(admin);
        var before = await factory.SnapshotAsync();
        var converted = factory.PdfConverter.Received.Count;

        using var create = await PostTemplateAsync(admin, content, $"Refused {Guid.NewGuid():N}", fileName, contentType);
        using var publish = await PublishAsync(admin, created.Id, content, fileName, contentType);
        using var preview = await PreviewAsync(admin, content, fileName, contentType);

        var messages = new List<string>();
        foreach (var response in new[] { create, publish, preview })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            messages.Add(problem.RootElement.GetProperty("errors").GetProperty("file")[0].GetString()!);
        }

        Assert.Single(messages.Distinct());
        Assert.Equal(before, await factory.SnapshotAsync());
        Assert.Equal(converted, factory.PdfConverter.Received.Count);
        Assert.Equal(1, (await factory.TemplateRowAsync(created.Id)).CurrentVersion);
        return messages[0];
    }

    [Fact]
    [Trait("AC", "AC-12.4")]
    public async Task Every_unknown_tag_is_named_exactly_as_written()
    {
        var message = await FileErrorOnAllEndpointsAsync(Docx(extraBody: Para("{{legal_ful_name}} {{Start_Date}} {{ bogus }}")));

        Assert.Contains("{{legal_ful_name}}", message, StringComparison.Ordinal);
        Assert.Contains("{{Start_Date}}", message, StringComparison.Ordinal);
        Assert.Contains("{{bogus}}", message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-12.4")]
    public async Task An_unknown_tag_split_across_runs_is_still_named()
    {
        var extra = "<w:p><w:r><w:t>{{no_</w:t></w:r><w:proofErr w:type=\"spellStart\"/><w:r><w:t>such}}</w:t></w:r></w:p>";

        Assert.Contains("{{no_such}}", await FileErrorOnAllEndpointsAsync(Docx(extraBody: extra)), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-12.6")]
    public async Task Every_missing_mandatory_tag_is_named()
    {
        var message = await FileErrorOnAllEndpointsAsync(DocxWithBody(Para("{{job_role}} {{preferred_name}}")));

        Assert.Contains("{{legal_full_name}}", message, StringComparison.Ordinal);
        Assert.Contains("{{hourly_rate}}", message, StringComparison.Ordinal);
        Assert.DoesNotContain("{{job_role}}", message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("AC", "AC-12.7")]
    [InlineData("An open {{brace", "unclosed")]
    [InlineData("A stray brace}}", "stray")]
    [InlineData("An empty {{}} tag", "empty")]
    public async Task A_malformed_tag_is_refused_and_says_what_is_wrong(string text, string expected)
    {
        var message = await FileErrorOnAllEndpointsAsync(Docx(extraBody: Para(text)));

        Assert.Contains(expected, message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public async Task Wrong_extension_content_type_or_signature_is_refused()
    {
        Assert.Equal("File must be a Word document (.docx).", await FileErrorOnAllEndpointsAsync(Docx(), "t.doc"));
        Assert.Equal("File must be a Word document (.docx).", await FileErrorOnAllEndpointsAsync(Docx(), contentType: "application/pdf"));
        Assert.Equal("File must be a Word document (.docx).", await FileErrorOnAllEndpointsAsync(PdfBytes()));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public async Task A_macro_enabled_file_and_a_corrupt_package_are_refused()
    {
        Assert.Contains("Macro-enabled", await FileErrorOnAllEndpointsAsync(Docx(mainType: DocxType.Replace("officedocument.wordprocessingml.document", "ms-word.document.macroEnabled", StringComparison.Ordinal) + ".main+xml")), StringComparison.Ordinal);
        Assert.Contains("Macro-enabled", await FileErrorOnAllEndpointsAsync(Docx(vba: true)), StringComparison.Ordinal);
        Assert.Equal("The file is not a valid Word document.", await FileErrorOnAllEndpointsAsync(Docx().AsSpan(0, 200).ToArray()));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public async Task A_file_linking_to_external_content_is_refused()
    {
        var image = "<Relationship Id=\"rIdX\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"http://api/x.png\" TargetMode=\"External\"/>";

        Assert.Equal("Word document must not link to external content.", await FileErrorOnAllEndpointsAsync(Docx(relationship: image)));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public async Task A_package_with_broken_document_xml_is_refused()
    {
        var broken = DocxWithBody("<w:p><w:r><w:t>{{job_role}}</w:r></w:p>");

        Assert.Equal("The file is not a valid Word document.", await FileErrorOnAllEndpointsAsync(broken));
    }

    [Fact]
    [Trait("AC", "AC-12.8")]
    public async Task A_file_over_10_MB_and_a_zip_bomb_are_refused()
    {
        var big = new byte[(10 * 1024 * 1024) + 1];
        big[0] = 0x50;

        Assert.Equal("File must be at most 10 MB.", await FileErrorOnAllEndpointsAsync(big));
        Assert.Equal("The file is too large when unpacked.", await FileErrorOnAllEndpointsAsync(ZipBomb()));
    }

    private static byte[] PdfBytes() => System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 not a word file");

    /// <summary>A package whose body is exactly <paramref name="body"/> (no automatic mandatory tags).</summary>
    private static byte[] DocxWithBody(string body)
    {
        using var source = new System.IO.Compression.ZipArchive(new MemoryStream(Docx()), System.IO.Compression.ZipArchiveMode.Read);
        using var output = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(output, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in source.Entries)
            {
                using var target = new StreamWriter(zip.CreateEntry(entry.FullName).Open());
                if (entry.FullName == "word/document.xml")
                {
                    target.Write($"<?xml version=\"1.0\" encoding=\"UTF-8\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>{body}</w:body></w:document>");
                }
                else
                {
                    using var reader = new StreamReader(entry.Open());
                    target.Write(reader.ReadToEnd());
                }
            }
        }

        return output.ToArray();
    }
}
