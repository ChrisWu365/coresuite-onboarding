using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.EmailTemplates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmailTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Saving a template: the next email uses it, bad wording is refused, and a stale copy cannot overwrite a newer one.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailTemplateUpdateTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-08.3")]
    public async Task A_saved_template_is_used_by_the_next_email_and_the_save_is_audited()
    {
        using var admin = await AdminAsync();
        try
        {
            var saved = await SaveOkAsync(admin, EmailTemplateKey.Invitation, "Welcome, {{Position}}", "Apply here: {{Link}} before {{ExpiresAt}}");

            Assert.Equal(ApiFactory.AdminEmail, saved.EditedByEmail);
            var email = UniqueEmail();
            var link = await CreateAsync(admin, email, sendEmail: true);
            var sent = Assert.Single(factory.SentTo(email));
            Assert.Equal("Welcome, Site Manager", sent.Subject);
            Assert.StartsWith($"Hello Jane Doe,\n\nApply here: {link.SubmissionUrl} before ", sent.Body, StringComparison.Ordinal);
            var audit = (await factory.TemplateAuditAsync(EmailTemplateKey.Invitation)).Last();
            Assert.Equal((EmailTemplateAuditActions.Updated, AuditLog.EmailTemplateEntity), (audit.Action, audit.EntityType));
            Assert.NotEqual(string.Empty, audit.Actor);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-08.5")]
    public async Task A_candidate_named_like_a_placeholder_is_inserted_as_plain_text()
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail();

        var link = await CreateAsync(admin, email, sendEmail: true, fullName: "{{Link}}");

        var sent = Assert.Single(factory.SentTo(email));
        Assert.StartsWith("Hello {{Link}},\n\n", sent.Body, StringComparison.Ordinal);
        Assert.Equal(1, sent.Body.Split(link.SubmissionUrl).Length - 1);
    }

    [Theory]
    [InlineData("S {{Nope}}", "Text {{Link}}", "subject", "{{Nope}}")]
    [InlineData("S", "Text {{Link}} {{link}}", "body", "{{link}}")]
    [InlineData("S", "No link here", "body", "{{Link}}")]
    [InlineData("S", "{{Link}} {{Content}}", "body", "{{Content}}")]
    [Trait("AC", "AC-08.4")]
    public async Task Bad_placeholders_are_refused_naming_the_field_and_the_placeholder_and_nothing_is_saved(
        string subject, string body, string field, string placeholder)
    {
        using var admin = await AdminAsync();
        var before = await GetOkAsync(admin, EmailTemplateKey.Invitation);
        var auditRows = (await factory.TemplateAuditAsync(EmailTemplateKey.Invitation)).Count;

        using var response = await PutAsync(admin, EmailTemplateKey.Invitation, subject, body, before.Version);

        await AssertFieldErrorAsync(response, field, placeholder);
        Assert.Equal(Snapshot(before), Snapshot(await GetOkAsync(admin, EmailTemplateKey.Invitation)));
        Assert.Equal(auditRows, (await factory.TemplateAuditAsync(EmailTemplateKey.Invitation)).Count);
    }

    [Fact]
    [Trait("AC", "AC-08.4")]
    public async Task The_default_layout_needs_its_content_placeholder_and_takes_no_subject()
    {
        using var admin = await AdminAsync();
        var before = await GetOkAsync(admin, EmailTemplateKey.Default);

        using var noContent = await PutAsync(admin, EmailTemplateKey.Default, null, "Hello {{Name}}", before.Version);
        using var withSubject = await PutAsync(admin, EmailTemplateKey.Default, "Subject", "{{Content}}", before.Version);

        await AssertFieldErrorAsync(noContent, "body", "{{Content}}");
        await AssertFieldErrorAsync(withSubject, "subject", "no subject");
        foreach (var blank in new[] { string.Empty, "  " })
        {
            using var blankSubject = await PutAsync(admin, EmailTemplateKey.Default, blank, "{{Content}}", before.Version);
            await AssertFieldErrorAsync(blankSubject, "subject", "no subject");
        }

        Assert.Equal(Snapshot(before), Snapshot(await GetOkAsync(admin, EmailTemplateKey.Default)));
    }

    [Theory]
    [InlineData("", "{{Link}}", "subject")]
    [InlineData("two\nlines", "{{Link}}", "subject")]
    [InlineData("S", "", "body")]
    [InlineData("S", "   ", "body")]
    [Trait("AC", "AC-08.3")]
    public async Task Missing_or_malformed_text_is_a_400_on_its_field(string subject, string body, string field)
    {
        using var admin = await AdminAsync();
        var before = await GetOkAsync(admin, EmailTemplateKey.Invitation);

        using var response = await PutAsync(admin, EmailTemplateKey.Invitation, subject, body, before.Version);

        await AssertFieldErrorAsync(response, field, string.Empty);
        Assert.Equal(Snapshot(before), Snapshot(await GetOkAsync(admin, EmailTemplateKey.Invitation)));
    }

    [Fact]
    [Trait("AC", "AC-08.3")]
    public async Task The_length_limits_are_200_for_the_subject_and_10000_for_the_body()
    {
        using var admin = await AdminAsync();
        var current = await GetOkAsync(admin, EmailTemplateKey.Invitation);
        try
        {
            using var tooLongSubject = await PutAsync(admin, EmailTemplateKey.Invitation, new string('s', 201), "{{Link}}", current.Version);
            using var tooLongBody = await PutAsync(admin, EmailTemplateKey.Invitation, "S", "{{Link}}" + new string('b', 9_993), current.Version);
            using var atTheLimits = await PutAsync(admin, EmailTemplateKey.Invitation, new string('s', 200), "{{Link}}" + new string('b', 9_992), current.Version);

            await AssertFieldErrorAsync(tooLongSubject, "subject", "200");
            await AssertFieldErrorAsync(tooLongBody, "body", "10000");
            Assert.Equal(HttpStatusCode.OK, atTheLimits.StatusCode);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-08.8")]
    public async Task A_save_from_a_stale_copy_is_409_and_keeps_the_first_text()
    {
        using var admin = await AdminAsync();
        var staleCopy = await GetOkAsync(admin, EmailTemplateKey.ContractNotification);
        var auditRows = (await factory.TemplateAuditAsync(EmailTemplateKey.ContractNotification)).Count;
        try
        {
            var first = await SaveOkAsync(admin, EmailTemplateKey.ContractNotification, "First {{ContractTitle}}", "First text");

            using var second = await PutAsync(admin, EmailTemplateKey.ContractNotification, "Second", "Second text", staleCopy.Version);

            Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
            Assert.Equal(first.Version, (await GetOkAsync(admin, EmailTemplateKey.ContractNotification)).Version);
            var kept = await GetOkAsync(admin, EmailTemplateKey.ContractNotification);
            Assert.Equal(("First {{ContractTitle}}", "First text"), (kept.Subject, kept.Body));
            Assert.Equal(auditRows + 1, (await factory.TemplateAuditAsync(EmailTemplateKey.ContractNotification)).Count);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-08.3")]
    public async Task A_save_without_a_version_is_a_400()
    {
        using var admin = await AdminAsync();

        using var response = await admin.PutAsJsonAsync(Url(EmailTemplateKey.Invitation), new { subject = "S", body = "{{Link}}" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
