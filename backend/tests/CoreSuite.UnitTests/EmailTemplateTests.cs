using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailTemplates;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>The entity's edit and reset, and the placeholder rules of a draft (slice 08).</summary>
public class EmailTemplateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 1, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("AC", "AC-08.3")]
    public void Update_replaces_the_wording_and_records_the_editor_and_reset_restores_it()
    {
        var template = new EmailTemplate(EmailTemplateKey.Invitation);
        var predefined = (template.Subject, template.Body);
        Assert.True(template.IsPredefined);

        template.Update("New subject", "New {{Link}}", "admin@example.com", Now);

        Assert.Equal(("New subject", "New {{Link}}"), (template.Subject, template.Body));
        Assert.Equal((Now, "admin@example.com"), (template.EditedAt, template.EditedByEmail));
        Assert.False(template.IsPredefined);

        template.Reset();

        Assert.Equal(predefined, (template.Subject, template.Body));
        Assert.Null(template.EditedAt);
        Assert.Null(template.EditedByEmail);
    }

    [Fact]
    public void Only_the_default_layout_goes_without_a_subject()
    {
        Assert.Throws<ArgumentException>(() => new EmailTemplate(EmailTemplateKey.Default).Update("Subject", "{{Content}}", "a@b.c", Now));
        Assert.Throws<ArgumentException>(() => new EmailTemplate(EmailTemplateKey.Invitation).Update(null, "{{Link}}", "a@b.c", Now));
        Assert.Throws<ArgumentException>(() => new EmailTemplate(EmailTemplateKey.Invitation).Update(" ", "{{Link}}", "a@b.c", Now));
    }

    [Fact]
    public void Wording_beyond_the_limits_is_refused()
    {
        var template = new EmailTemplate(EmailTemplateKey.Invitation);

        Assert.Throws<ArgumentException>(() => template.Update(new string('s', 201), "{{Link}}", "a@b.c", Now));
        Assert.Throws<ArgumentException>(() => template.Update("S", new string('b', 10_001), "a@b.c", Now));
        Assert.Throws<ArgumentException>(() => template.Update("S", " ", "a@b.c", Now));
    }

    [Theory]
    [InlineData(EmailTemplateKey.Invitation)]
    [InlineData(EmailTemplateKey.ContractNotification)]
    [InlineData(EmailTemplateKey.HsNotification)]
    [InlineData(EmailTemplateKey.Default)]
    [Trait("AC", "AC-08.4")]
    public void The_predefined_wording_of_every_template_passes_its_own_check(EmailTemplateKey key)
    {
        var definition = EmailTemplateCatalog.Of(key);

        Assert.Null(EmailTemplateDraft.Check(key, definition.Subject, definition.Body));
    }

    [Fact]
    [Trait("AC", "AC-08.4")]
    public void An_unknown_placeholder_in_the_subject_or_body_names_the_field_and_the_placeholder()
    {
        var inSubject = EmailTemplateDraft.Check(EmailTemplateKey.Invitation, "Hi {{Nope}}", "{{Link}}");
        var inBody = EmailTemplateDraft.Check(EmailTemplateKey.Invitation, "Hi", "{{Link}} {{link}}");
        var notAllowedHere = EmailTemplateDraft.Check(EmailTemplateKey.Invitation, "Hi", "{{Link}} {{Content}}");

        Assert.Equal(("subject", ErrorKind.Validation), (inSubject!.Field, inSubject.Kind));
        Assert.Contains("{{Nope}}", inSubject.Message, StringComparison.Ordinal);
        Assert.Equal("body", inBody!.Field);
        Assert.Contains("{{link}}", inBody.Message, StringComparison.Ordinal);
        Assert.Contains("{{Content}}", notAllowedHere!.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(EmailTemplateKey.Invitation, "Link")]
    [InlineData(EmailTemplateKey.HsNotification, "Link")]
    [InlineData(EmailTemplateKey.Default, "Content")]
    [Trait("AC", "AC-08.4")]
    public void A_body_without_its_required_placeholder_is_refused_naming_it(EmailTemplateKey key, string required)
    {
        var subject = key == EmailTemplateKey.Default ? null : "Subject";

        var error = EmailTemplateDraft.Check(key, subject, "No placeholders here");

        Assert.Equal("body", error!.Field);
        Assert.Contains($"{{{{{required}}}}}", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-08.4")]
    public void The_default_layout_has_no_subject_and_the_other_templates_need_one()
    {
        var withSubject = EmailTemplateDraft.Check(EmailTemplateKey.Default, "Subject", "{{Content}}");
        var withoutSubject = EmailTemplateDraft.Check(EmailTemplateKey.ContractNotification, null, "Text");

        Assert.Equal("subject", withSubject!.Field);
        Assert.Equal("subject", withoutSubject!.Field);
        Assert.Null(EmailTemplateDraft.Check(EmailTemplateKey.ContractNotification, "S", "Text"));
    }

    [Theory]
    [InlineData("invitation", true, EmailTemplateKey.Invitation)]
    [InlineData("Default", true, EmailTemplateKey.Default)]
    [InlineData("0", false, default(EmailTemplateKey))]
    [InlineData("nope", false, default(EmailTemplateKey))]
    [InlineData(null, false, default(EmailTemplateKey))]
    [Trait("AC", "AC-08.9")]
    public void A_key_is_found_by_name_only(string? name, bool found, EmailTemplateKey expected)
    {
        Assert.Equal(found, EmailTemplateCatalog.TryParse(name, out var key));
        Assert.Equal(expected, key);
    }
}
