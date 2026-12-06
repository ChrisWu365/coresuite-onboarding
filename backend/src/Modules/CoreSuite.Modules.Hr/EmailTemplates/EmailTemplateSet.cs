using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.EmailTemplates;

/// <summary>The stored templates, read once so a batch of emails does not query per email.</summary>
internal sealed class EmailTemplateSet(IReadOnlyDictionary<EmailTemplateKey, EmailTemplate> templates)
{
    /// <summary>Renders the stored template of <paramref name="key"/> inside the stored default layout.</summary>
    public RenderedEmail Render(EmailTemplateKey key, IReadOnlyDictionary<string, string> values)
    {
        var (subject, body) = WordingOf(key);
        return EmailTemplateRenderer.Compose(subject, body, WordingOf(EmailTemplateKey.Default).Body, values);
    }

    /// <summary>
    /// Renders an unsaved draft with the template's sample data. A draft of the default layout wraps sample text; any
    /// other draft goes into the stored default layout.
    /// </summary>
    public RenderedEmail RenderDraft(EmailTemplateKey key, string? subject, string body)
    {
        var sample = EmailTemplateCatalog.Of(key).Sample;
        if (key != EmailTemplateKey.Default)
        {
            return EmailTemplateRenderer.Compose(subject, body, WordingOf(EmailTemplateKey.Default).Body, sample);
        }

        var sampleContent = sample["Content"];
        return EmailTemplateRenderer.Compose(null, sampleContent, body, sample);
    }

    // Startup is migrate, seed, serve and the API cannot delete rows: a missing row is a broken deployment, not a case to hide.
    private (string? Subject, string Body) WordingOf(EmailTemplateKey key) =>
        templates.TryGetValue(key, out var stored)
            ? (stored.Subject, stored.Body)
            : throw new InvalidOperationException($"Email template {key} is missing; startup seeding did not run.");
}

internal static class EmailTemplateRendering
{
    public static async Task<EmailTemplateSet> LoadEmailTemplatesAsync(this HrDbContext db, CancellationToken ct) =>
        new(await db.EmailTemplates.AsNoTracking().ToDictionaryAsync(template => template.Key, ct));

    /// <summary>Reads the templates and renders one email; a sender with many emails loads the set once instead.</summary>
    public static async Task<RenderedEmail> RenderEmailAsync(
        this HrDbContext db, EmailTemplateKey key, IReadOnlyDictionary<string, string> values, CancellationToken ct) =>
        (await db.LoadEmailTemplatesAsync(ct)).Render(key, values);
}
