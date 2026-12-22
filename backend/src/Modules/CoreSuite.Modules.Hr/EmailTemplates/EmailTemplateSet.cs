namespace CoreSuite.Modules.Hr.EmailTemplates;

/// <summary>The stored templates and the company they speak for, read once so a batch of emails does not query per email (<see cref="TenantMail"/> makes it).</summary>
internal sealed class EmailTemplateSet(IReadOnlyDictionary<EmailTemplateKey, EmailTemplate> templates, string companyName)
{
    /// <summary>The tenant's name, filled into <c>{{CompanyName}}</c> of every email (AC-34.19, AC-34.22).</summary>
    public string CompanyName { get; } = companyName;

    /// <summary>Renders the stored template of <paramref name="key"/> inside the stored default layout.</summary>
    public RenderedEmail Render(EmailTemplateKey key, IReadOnlyDictionary<string, string> values)
    {
        var (subject, body) = WordingOf(key);
        // The tenant's name wins over any value the caller passes: a candidate's data can never sign an email.
        var filled = new Dictionary<string, string>(values) { [EmailTemplateCatalog.CompanyName] = CompanyName };
        return EmailTemplateRenderer.Compose(subject, body, WordingOf(EmailTemplateKey.Default).Body, filled);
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
