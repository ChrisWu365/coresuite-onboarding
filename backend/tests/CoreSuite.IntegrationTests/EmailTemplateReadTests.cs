using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailTemplates;
using static CoreSuite.IntegrationTests.EmailTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The four seeded templates and how they are listed and read.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailTemplateReadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-08.1")]
    [Trait("AC", "AC-08.2")]
    [Trait("AC", "AC-20.1")]
    public async Task A_migrated_database_lists_the_nine_predefined_templates_with_no_edit_information()
    {
        using var admin = await AdminAsync();

        var templates = (await admin.GetFromJsonAsync<List<EmailTemplateResponse>>(TemplatesUrl))!;

        Assert.Equal(
            [EmailTemplateKey.Invitation, EmailTemplateKey.ContractNotification, EmailTemplateKey.HsNotification, EmailTemplateKey.LinkResent, EmailTemplateKey.AgreementReady, EmailTemplateKey.AgreementSigned, EmailTemplateKey.OnboardingComplete, EmailTemplateKey.ChangesRequested, EmailTemplateKey.Default],
            templates.Select(template => template.Key));
        Assert.Equal(
            ["Employee onboarding invitation", "Contract notification", "H&S notification", "Link resent", "Agreement ready", "Agreement signed", "Onboarding complete", "Changes requested", "Default"], templates.Select(template => template.Name));
        Assert.All(templates, template =>
        {
            Assert.Null(template.EditedAt);
            Assert.Null(template.EditedByEmail);
        });
        Assert.Equal(
            ["Please complete your candidate details", "Your employment contract: {{ContractTitle}}", "Your health and safety documents", "Your new personal link", "Your employment agreement is ready", "Your signed employment agreement", "Your onboarding is complete", "Please update your details", null],
            templates.Select(template => template.Subject));
        Assert.Equal("Hello {{Name}},\n\n{{Content}}" + StoredSignOff, templates[8].Body);
        Assert.Equal(["Link"], templates[0].RequiredPlaceholders);
        Assert.Equal(["Name", "Position", "Link", "ExpiresAt", "CompanyName"], templates[0].AllowedPlaceholders);
        Assert.Empty(templates[1].RequiredPlaceholders);
        Assert.Equal(["Content"], templates[8].RequiredPlaceholders);
    }

    [Fact]
    [Trait("AC", "AC-11.16")]
    public async Task The_link_resent_template_is_seeded_with_its_wording_and_placeholders()
    {
        using var admin = await AdminAsync();

        var template = (await admin.GetFromJsonAsync<List<EmailTemplateResponse>>(TemplatesUrl))!.Single(row => row.Key == EmailTemplateKey.LinkResent);

        Assert.Equal("Link resent", template.Name);
        Assert.Equal("Your new personal link", template.Subject);
        Assert.Contains("{{Link}}", template.Body);
        Assert.Equal(["Name", "Link", "ExpiresAt", "CompanyName"], template.AllowedPlaceholders);
        Assert.Equal(["Link"], template.RequiredPlaceholders);
        Assert.Null(template.EditedAt);
    }

    [Fact]
    [Trait("AC", "AC-08.2")]
    public async Task An_edited_template_lists_when_and_by_whom_it_was_saved()
    {
        using var admin = await AdminAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.HsNotification, "Edited subject", "Edited {{Link}}");

            var listed = (await admin.GetFromJsonAsync<List<EmailTemplateResponse>>(TemplatesUrl))!.Single(template => template.Key == EmailTemplateKey.HsNotification);
            Assert.Equal("Edited subject", listed.Subject);
            Assert.Equal(ApiFactory.AdminEmail, listed.EditedByEmail);
            Assert.InRange(listed.EditedAt!.Value, before, DateTimeOffset.UtcNow.AddSeconds(5));
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-08.1")]
    public async Task Starting_again_seeds_nothing_twice_and_keeps_an_edited_template()
    {
        using var admin = await AdminAsync();
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.Invitation, "Kept subject", "Kept {{Link}}");

            await factory.Services.InitializeHrModuleAsync();

            var templates = (await admin.GetFromJsonAsync<List<EmailTemplateResponse>>(TemplatesUrl))!;
            Assert.Equal(9, templates.Count);
            Assert.Equal("Kept subject", templates[0].Subject);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-20.2")]
    public async Task Starting_again_keeps_an_edited_default_layout_and_does_not_add_the_new_sign_off()
    {
        using var admin = await AdminAsync();
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.Default, null, "Dear {{Name}}\n{{Content}}");

            await factory.Services.InitializeHrModuleAsync();

            var layout = await GetOkAsync(admin, EmailTemplateKey.Default);
            Assert.Equal("Dear {{Name}}\n{{Content}}", layout.Body);
            Assert.NotNull(layout.EditedAt);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-08.9")]
    public async Task An_unknown_template_is_404_on_every_route()
    {
        using var admin = await AdminAsync();
        const string Url = TemplatesUrl + "/Nope";

        using var get = await admin.GetAsync(Url);
        using var put = await admin.PutAsJsonAsync(Url, new { subject = "S", body = "B", version = 1 });
        using var preview = await admin.PostAsJsonAsync(Url + "/preview", new { subject = "S", body = "B" });
        using var test = await admin.PostAsJsonAsync(Url + "/test-email", new { subject = "S", body = "B" });
        using var reset = await admin.PostAsync(Url + "/reset", null);
        using var numeric = await admin.GetAsync(TemplatesUrl + "/0");

        Assert.All(new[] { get, put, preview, test, reset, numeric }, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }

    [Fact]
    [Trait("AC", "AC-08.9")]
    public async Task Every_template_endpoint_answers_401_without_a_token_and_403_for_a_user_without_a_membership()
    {
        using var anonymous = factory.CreateClient();
        using var staff = await factory.CreateStaffClientAsync();

        foreach (var client in new[] { anonymous, staff })
        {
            var expected = client == anonymous ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden;
            using var list = await client.GetAsync(TemplatesUrl);
            using var get = await client.GetAsync(Url(EmailTemplateKey.Invitation));
            using var put = await PutAsync(client, EmailTemplateKey.Invitation, "S", "{{Link}}", 1);
            using var preview = await PreviewAsync(client, EmailTemplateKey.Invitation, "S", "{{Link}}");
            using var test = await TestEmailAsync(client, EmailTemplateKey.Invitation, "S", "{{Link}}");
            using var reset = await ResetAsync(client, EmailTemplateKey.Invitation);

            Assert.All(new[] { list, get, put, preview, test, reset }, response => Assert.Equal(expected, response.StatusCode));
        }

        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.Subject.StartsWith("[Test] ", StringComparison.Ordinal) && mail.To != ApiFactory.AdminEmail);
    }
}
