using CoreSuite.Modules.Hr.EmailTemplates;

namespace CoreSuite.UnitTests;

/// <summary>Placeholder filling and the predefined wording each sender renders (slice 08).</summary>
public class EmailTemplateRenderingTests
{
    private const string Footer = "\n\nYou received this email because your onboarding has been started. If you did not expect it, please ignore it and do not use the link.";

    /// <summary>What the seeded Default layout adds after every email once the company's name is filled in (AC-20.1, AC-34.19).</summary>
    internal const string SignOff = "\n\nKind regards,\nAcme Ltd" + Footer;

    private const string StoredSignOff = "\n\nKind regards,\n{{CompanyName}}" + Footer;

    private static readonly EmailTemplateSet Seeded = new(
        Enum.GetValues<EmailTemplateKey>().ToDictionary(key => key, key => new EmailTemplate(key)), "Acme Ltd");

    private static Dictionary<string, string> Values(params (string Name, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Name, pair => pair.Value);

    [Fact]
    [Trait("AC", "AC-08.5")]
    public void A_value_that_contains_a_placeholder_is_inserted_as_plain_text_and_not_expanded()
    {
        var values = Values(("Name", "{{Link}}"), ("Link", "https://example.com/secret"));

        var email = EmailTemplateRenderer.Compose("Hi {{Name}}", "{{Name}} {{Link}}", "Hello {{Name}},\n\n{{Content}}", values);

        Assert.Equal("Hi {{Link}}", email.Subject);
        Assert.Equal("Hello {{Link}},\n\n{{Link}} https://example.com/secret", email.Body);
    }

    [Fact]
    [Trait("AC", "AC-08.5")]
    public void Content_that_looks_like_a_placeholder_is_not_expanded_by_the_layout()
    {
        var email = EmailTemplateRenderer.Compose(null, "{{Name}}", "{{Content}} / {{Name}}", Values(("Name", "{{Content}}")));

        Assert.Equal("{{Content}} / {{Content}}", email.Body);
    }

    [Fact]
    public void A_name_without_a_value_stays_as_written_and_trailing_blank_lines_are_dropped()
    {
        var email = EmailTemplateRenderer.Compose("S", "Text {{Unknown}}\n\n{{Deadline}}", "{{Content}}", Values(("Deadline", string.Empty)));

        Assert.Equal("Text {{Unknown}}", email.Body);
    }

    [Theory]
    [InlineData("a {{Link}} b {{ Link }} {{link}} {{}}", new[] { "Link", " Link ", "link", "" })]
    [InlineData("no placeholders {single} {{ open", new string[0])]
    public void Placeholders_are_found_exactly_as_written(string text, string[] expected) =>
        Assert.Equal(expected, EmailTemplateRenderer.PlaceholdersIn(text));

    [Fact]
    [Trait("AC", "AC-08.1")]
    [Trait("AC", "AC-20.4")]
    public void The_predefined_invitation_renders_exactly_the_text_sent_before_templates_existed()
    {
        var email = Seeded.Render(EmailTemplateKey.Invitation, Values(
            ("Name", "Jane Doe"), ("Position", "Site Manager"), ("Link", "https://x.test/onboard/T"), ("ExpiresAt", "9 December 2026 10:00 UTC")));

        Assert.Equal("Please complete your candidate details", email.Subject);
        Assert.Equal(
            "Hello Jane Doe,\n\nPlease complete your details for the position \"Site Manager\" using this personal link:\n\n"
            + "https://x.test/onboard/T\n\nThe link expires on 9 December 2026 10:00 UTC. Do not share it with anyone." + SignOff,
            email.Body);
    }

    [Fact]
    [Trait("AC", "AC-08.1")]
    public void The_predefined_hs_notification_renders_exactly_the_text_sent_before_templates_existed()
    {
        var email = Seeded.Render(EmailTemplateKey.HsNotification, Values(
            ("Name", "Jane Doe"), ("Link", "https://x.test/hs/T"), ("ExpiresAt", "9 December 2026 10:00 UTC")));

        Assert.Equal("Your health and safety documents", email.Subject);
        Assert.Equal(
            "Hello Jane Doe,\n\nPlease read and acknowledge your health and safety documents using this personal link:\n\n"
            + "https://x.test/hs/T\n\nThe link expires on 9 December 2026 10:00 UTC. Do not share it with anyone." + SignOff,
            email.Body);
    }

    [Fact]
    [Trait("AC", "AC-08.1")]
    public void The_predefined_contract_notification_only_gains_the_greeting()
    {
        var withDeadline = Seeded.Render(EmailTemplateKey.ContractNotification, Values(
            ("Name", "Jane Doe"), ("ContractTitle", "Agreement"), ("Deadline", "Please return it signed by 9 December 2026.")));
        var withoutDeadline = Seeded.Render(EmailTemplateKey.ContractNotification, Values(
            ("Name", "Jane Doe"), ("ContractTitle", "Agreement"), ("Deadline", string.Empty)));

        Assert.Equal("Your employment contract: Agreement", withDeadline.Subject);
        Assert.Equal(
            "Hello Jane Doe,\n\nPlease find your employment contract \"Agreement\" attached.\n\nPlease return it signed by 9 December 2026." + SignOff,
            withDeadline.Body);
        Assert.Equal("Hello Jane Doe,\n\nPlease find your employment contract \"Agreement\" attached." + SignOff, withoutDeadline.Body);
    }

    [Fact]
    [Trait("AC", "AC-08.1")]
    [Trait("AC", "AC-20.1")]
    public void The_default_layout_has_no_subject()
    {
        var definition = EmailTemplateCatalog.Of(EmailTemplateKey.Default);

        Assert.Null(definition.Subject);
        Assert.Null(new EmailTemplate(EmailTemplateKey.Default).Subject);
        Assert.Equal("Hello {{Name}},\n\n{{Content}}" + StoredSignOff, definition.Body);
        Assert.Equal(9, EmailTemplateCatalog.All.Count());
    }

    [Fact]
    [Trait("AC", "AC-08.6")]
    public void A_draft_of_the_default_layout_wraps_sample_text_and_a_draft_of_another_template_uses_the_stored_layout()
    {
        var layoutDraft = Seeded.RenderDraft(EmailTemplateKey.Default, null, "Dear {{Name}}\n{{Content}}\nRegards");
        var invitationDraft = Seeded.RenderDraft(EmailTemplateKey.Invitation, "Hi {{Name}}", "Use {{Link}}");

        Assert.Null(layoutDraft.Subject);
        Assert.Equal("Dear Alex Taylor\nThis is where the text of each email appears.\nRegards", layoutDraft.Body);
        Assert.Equal("Hi Alex Taylor", invitationDraft.Subject);
        Assert.Equal("Hello Alex Taylor,\n\nUse https://example.com/onboard/sample-link" + SignOff.Replace("Acme Ltd", "Harbour Crew", StringComparison.Ordinal), invitationDraft.Body);
    }

    [Fact]
    [Trait("AC", "AC-34.22")]
    public void CompanyName_is_a_known_optional_placeholder_of_every_template_with_a_sample_value()
    {
        // The wording of a template an admin edits may use it anywhere; no template requires it.
        Assert.All(EmailTemplateCatalog.All, definition =>
        {
            Assert.Contains("CompanyName", definition.Allowed);
            Assert.DoesNotContain("CompanyName", definition.Required);
            Assert.Equal("Harbour Crew", definition.Sample["CompanyName"]);
        });
    }

    [Fact]
    [Trait("AC", "AC-34.22")]
    public void The_company_name_is_filled_in_the_body_the_subject_and_the_layout_from_the_tenant_not_from_the_caller()
    {
        var templates = new Dictionary<EmailTemplateKey, EmailTemplate>(Enum.GetValues<EmailTemplateKey>().ToDictionary(key => key, key => new EmailTemplate(key)));

        // A caller's own "CompanyName" value cannot replace the tenant's name: the set decides it.
        var email = new EmailTemplateSet(templates, "Acme Ltd").Render(EmailTemplateKey.Invitation, Values(("Name", "Jo"), ("Position", "P"), ("Link", "L"), ("ExpiresAt", "E"), ("CompanyName", "Evil Ltd")));

        Assert.EndsWith("Kind regards,\nAcme Ltd" + Footer, email.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("Evil Ltd", email.Body, StringComparison.Ordinal);
    }
}
