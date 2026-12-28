using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailTemplates;
using static CoreSuite.IntegrationTests.EmailTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The "agreement ready" template: predefined wording, preview and reset (Slice 08 rules).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-13.21")]
public class EmailTemplateAgreementReadyTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task It_is_seeded_with_its_predefined_wording_and_placeholders()
    {
        using var admin = await AdminAsync();

        var template = (await admin.GetFromJsonAsync<List<EmailTemplateResponse>>(TemplatesUrl))!.Single(row => row.Key == EmailTemplateKey.AgreementReady);

        Assert.Equal("Agreement ready", template.Name);
        Assert.Equal("Your employment agreement is ready", template.Subject);
        Assert.Contains("{{Link}}", template.Body);
        Assert.Equal(["Name", "Link", "ExpiresAt", "CompanyName"], template.AllowedPlaceholders);
        Assert.Equal(["Link"], template.RequiredPlaceholders);
    }

    [Fact]
    public async Task A_preview_renders_the_unsaved_wording_with_sample_data_and_saves_nothing()
    {
        using var admin = await AdminAsync();
        var before = await GetOkAsync(admin, EmailTemplateKey.AgreementReady);

        using var response = await PreviewAsync(admin, EmailTemplateKey.AgreementReady, "Hi {{Name}}", "Read it at {{Link}}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<EmailTemplatePreviewResponse>())!;
        Assert.Equal("Hi Alex Taylor", preview.Subject);
        Assert.Contains("Read it at https://example.com/onboard/sample-link", preview.Body);
        Assert.Equal(Snapshot(before), Snapshot(await GetOkAsync(admin, EmailTemplateKey.AgreementReady)));
    }

    [Fact]
    public async Task An_edit_can_be_reset_to_the_predefined_wording()
    {
        using var admin = await AdminAsync();
        var predefined = await GetOkAsync(admin, EmailTemplateKey.AgreementReady);
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.AgreementReady, "Custom", "Custom {{Link}}");

            using var response = await ResetAsync(admin, EmailTemplateKey.AgreementReady);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var reset = await GetOkAsync(admin, EmailTemplateKey.AgreementReady);
            Assert.Equal((predefined.Subject, predefined.Body), (reset.Subject, reset.Body));
            Assert.Null(reset.EditedAt);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }
}
