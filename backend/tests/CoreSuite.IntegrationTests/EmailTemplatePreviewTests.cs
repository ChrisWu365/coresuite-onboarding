using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailTemplates.SendTestEmail;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmailTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Previewing and test-sending unsaved wording: sample data, the signed-in admin only, nothing saved.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailTemplatePreviewTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-08.6")]
    [Trait("AC", "AC-20.4")]
    public async Task A_preview_renders_the_unsaved_wording_inside_the_default_layout_and_sends_and_saves_nothing()
    {
        using var admin = await AdminAsync();
        var before = await GetOkAsync(admin, EmailTemplateKey.Invitation);
        var sentBefore = factory.EmailSender.Sent.Count;
        var attemptsBefore = factory.EmailSender.Attempts;

        using var response = await PreviewAsync(admin, EmailTemplateKey.Invitation, "Welcome {{Name}}", "Go to {{Link}} as {{Position}}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<EmailTemplatePreviewResponse>())!;
        Assert.Equal("Welcome Alex Taylor", preview.Subject);
        Assert.Equal("Hello Alex Taylor,\n\nGo to https://example.com/onboard/sample-link as Warehouse Operator" + SampleSignOff, preview.Body);
        Assert.Equal(Snapshot(before), Snapshot(await GetOkAsync(admin, EmailTemplateKey.Invitation)));
        Assert.Equal((sentBefore, attemptsBefore), (factory.EmailSender.Sent.Count, factory.EmailSender.Attempts));
    }

    [Fact]
    [Trait("AC", "AC-08.6")]
    public async Task A_preview_of_the_default_layout_has_no_subject_and_wraps_sample_text()
    {
        using var admin = await AdminAsync();

        using var response = await PreviewAsync(admin, EmailTemplateKey.Default, null, "Dear {{Name}}\n{{Content}}\nThe team");

        var preview = (await response.Content.ReadFromJsonAsync<EmailTemplatePreviewResponse>())!;
        Assert.Null(preview.Subject);
        Assert.Equal("Dear Alex Taylor\nThis is where the text of each email appears.\nThe team", preview.Body);
    }

    [Fact]
    [Trait("AC", "AC-08.6")]
    [Trait("AC", "AC-08.4")]
    public async Task A_preview_of_a_draft_with_an_unknown_placeholder_is_a_400_naming_it()
    {
        using var admin = await AdminAsync();

        using var response = await PreviewAsync(admin, EmailTemplateKey.ContractNotification, "S", "Hi {{Oops}}");

        await AssertFieldErrorAsync(response, "body", "{{Oops}}");
    }

    [Fact]
    [Trait("AC", "AC-08.11")]
    [Trait("AC", "AC-20.4")]
    public async Task A_test_email_goes_only_to_the_signed_in_admin_with_a_test_prefix_and_saves_nothing()
    {
        using var admin = await AdminAsync();
        var before = await GetOkAsync(admin, EmailTemplateKey.HsNotification);
        var sentBefore = factory.EmailSender.Sent.Count;

        using var response = await TestEmailAsync(admin, EmailTemplateKey.HsNotification, "Docs for {{Name}}", "Open {{Link}}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ApiFactory.AdminEmail, (await response.Content.ReadFromJsonAsync<TestEmailResponse>())!.SentTo);
        var mail = Assert.Single(factory.EmailSender.Sent.Skip(sentBefore));
        Assert.Equal(ApiFactory.AdminEmail, mail.To);
        Assert.Equal("[Test] Docs for Alex Taylor", mail.Subject);
        Assert.Equal(DefaultCompany, mail.Identity);
        Assert.Equal("Hello Alex Taylor,\n\nOpen https://example.com/hs/sample-link" + SampleSignOff, mail.Body);
        Assert.Null(mail.Attachment);
        Assert.Equal(Snapshot(before), Snapshot(await GetOkAsync(admin, EmailTemplateKey.HsNotification)));
    }

    [Fact]
    [Trait("AC", "AC-08.11")]
    public async Task A_test_email_of_the_default_layout_is_titled_with_the_template_name()
    {
        using var admin = await AdminAsync();
        var sentBefore = factory.EmailSender.Sent.Count;

        using var response = await TestEmailAsync(admin, EmailTemplateKey.Default, null, "{{Content}}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[Test] Default", Assert.Single(factory.EmailSender.Sent.Skip(sentBefore)).Subject);
    }

    [Fact]
    [Trait("AC", "AC-08.11")]
    public async Task A_test_email_that_cannot_be_sent_is_a_502_and_nothing_is_saved()
    {
        using var admin = await AdminAsync();
        var before = await GetOkAsync(admin, EmailTemplateKey.Invitation);
        factory.EmailSender.BeforeSend = () => throw new EmailNotConfiguredException();
        try
        {
            using var response = await TestEmailAsync(admin, EmailTemplateKey.Invitation, "S", "{{Link}}");

            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            Assert.Contains("The test email could not be sent. Email is not set up on this server. Ask your system administrator to set it up.", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            Assert.Equal(Snapshot(before), Snapshot(await GetOkAsync(admin, EmailTemplateKey.Invitation)));
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }
    }

    [Fact]
    [Trait("AC", "AC-08.11")]
    public async Task A_test_email_for_a_user_without_an_email_claim_is_a_502_and_sends_nothing()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var handler = ActivatorUtilities.CreateInstance<SendTestEmailHandler>(scope.ServiceProvider, new NoEmailUser());
        var attemptsBefore = factory.EmailSender.Attempts;

        var result = await handler.HandleAsync(
            nameof(EmailTemplateKey.Invitation), new EmailTemplateDraftRequest("S", "{{Link}}"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal((ErrorKind.BadGateway, "email_template_no_test_recipient"), (result.Error.Kind, result.Error.Code));
        Assert.Equal(attemptsBefore, factory.EmailSender.Attempts);
    }

    [Fact]
    [Trait("AC", "AC-08.11")]
    [Trait("AC", "AC-08.4")]
    public async Task A_test_email_with_a_bad_placeholder_is_a_400_and_sends_nothing()
    {
        using var admin = await AdminAsync();
        var attemptsBefore = factory.EmailSender.Attempts;

        using var response = await TestEmailAsync(admin, EmailTemplateKey.Invitation, "S", "No link");

        await AssertFieldErrorAsync(response, "body", "{{Link}}");
        Assert.Equal(attemptsBefore, factory.EmailSender.Attempts);
    }

    private sealed class NoEmailUser : ICurrentUser
    {
        public string? UserId => "admin-without-email";

        public string? Email => null;
    }
}
