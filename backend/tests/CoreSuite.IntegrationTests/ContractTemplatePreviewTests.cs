using System.Net;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.ContractTemplateKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The dry-run preview: a merged PDF, and nothing stored.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractTemplatePreviewTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-12.9")]
    public async Task A_valid_file_comes_back_as_a_pdf_of_the_file_merged_with_the_sample_data()
    {
        using var admin = await AdminAsync();
        var before = factory.PdfConverter.Received.Count;

        using var response = await PreviewAsync(admin, Docx("preview"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(FakePdfConverter.Output, await response.Content.ReadAsStringAsync());
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var merged = factory.PdfConverter.Received.Skip(before).Single();
        var text = TextOf(merged);
        Assert.Contains("preview Jane Sample Doe", text, StringComparison.Ordinal);
        Assert.Contains("Site Operator at $23.50", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-12.9")]
    public async Task A_preview_stores_nothing_and_writes_no_audit_row()
    {
        using var admin = await AdminAsync();
        await CreateOkAsync(admin);
        var before = await factory.SnapshotAsync();

        using var response = await PreviewAsync(admin, Docx("nothing kept"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before, await factory.SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-12.9")]
    public async Task A_missing_file_is_a_400_on_file()
    {
        using var admin = await AdminAsync();

        // A form with no part at all is refused by the framework before binding; a form without the file part reaches the validator.
        using var form = Form(content: null, title: "unrelated");
        using var response = await admin.PostAsync($"{Url}/preview", form);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "file", "File is required.");
    }

    [Fact]
    [Trait("AC", "AC-12.10")]
    public async Task A_converter_that_fails_is_a_502_with_a_friendly_message_and_nothing_is_stored()
    {
        using var admin = await AdminAsync();
        var before = await factory.SnapshotAsync();
        factory.PdfConverter.BeforeConvert = () => throw new PdfConversionException("The PDF converter timed out.");
        try
        {
            using var response = await PreviewAsync(admin, Docx());

            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("The preview is not available right now", body, StringComparison.Ordinal);
            Assert.DoesNotContain("timed out", body, StringComparison.Ordinal);
        }
        finally
        {
            factory.PdfConverter.BeforeConvert = null;
        }

        Assert.Equal(before, await factory.SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-12.10")]
    public async Task Create_and_new_version_work_while_the_converter_is_down()
    {
        using var admin = await AdminAsync();
        var converted = factory.PdfConverter.Received.Count;
        factory.PdfConverter.BeforeConvert = () => throw new PdfConversionException("down");
        try
        {
            var created = await CreateOkAsync(admin);
            var published = await PublishOkAsync(admin, created.Id);

            Assert.Equal(2, published.LatestVersion);
        }
        finally
        {
            factory.PdfConverter.BeforeConvert = null;
        }

        Assert.Equal(converted, factory.PdfConverter.Received.Count);
    }
}
