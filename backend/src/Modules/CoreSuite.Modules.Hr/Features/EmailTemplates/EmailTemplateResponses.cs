using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.EmailTemplates;

/// <summary>One email template as the admin sees it.</summary>
/// <param name="Key">Which email the template is for.</param>
/// <param name="Name">The name shown in the list.</param>
/// <param name="Subject">The subject; <c>null</c> for the default layout, which has none.</param>
/// <param name="Body">The plain-text body with <c>{{Placeholder}}</c> markers.</param>
/// <param name="AllowedPlaceholders">Placeholder names (without braces) the subject and body may use.</param>
/// <param name="RequiredPlaceholders">Placeholder names the body must contain.</param>
/// <param name="EditedAt">When it was last saved; <c>null</c> while it is the predefined wording.</param>
/// <param name="EditedByEmail">The email of the admin who last saved it; <c>null</c> while it is the predefined wording.</param>
/// <param name="Version">Send this back when saving; a save from an older version is refused with 409.</param>
public sealed record EmailTemplateResponse(
    EmailTemplateKey Key,
    string Name,
    string? Subject,
    string Body,
    IReadOnlyList<string> AllowedPlaceholders,
    IReadOnlyList<string> RequiredPlaceholders,
    DateTimeOffset? EditedAt,
    string? EditedByEmail,
    uint Version)
{
    internal static EmailTemplateResponse From(EmailTemplate template)
    {
        var definition = EmailTemplateCatalog.Of(template.Key);
        return new EmailTemplateResponse(
            template.Key, definition.Name, template.Subject, template.Body, definition.Allowed, definition.Required,
            template.EditedAt, template.EditedByEmail, template.Version);
    }
}

/// <summary>An unsaved template rendered with sample data inside the default layout.</summary>
/// <param name="Subject">The rendered subject; <c>null</c> for the default layout.</param>
/// <param name="Body">The rendered body.</param>
public sealed record EmailTemplatePreviewResponse(string? Subject, string Body)
{
    internal static EmailTemplatePreviewResponse From(RenderedEmail email) => new(email.Subject, email.Body);
}

/// <summary>Where the test email went.</summary>
/// <param name="SentTo">The signed-in admin's own address.</param>
public sealed record TestEmailResponse(string SentTo);

internal static class EmailTemplateErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "email_template_not_found", "Email template not found.");

    public static readonly Error StaleVersion = new(
        ErrorKind.Conflict, "email_template_stale", "The template was changed by someone else. Reload it and apply your edit again.", "version");

    public static readonly Error NoTestRecipient = new(
        ErrorKind.BadGateway, "email_template_no_test_recipient", "Your account has no email address to send the test email to.");

    public static Error TestEmailFailed(EmailFailureReason reason) => EmailFailures.ToError(reason, "The test email could not be sent.");

    public static Error SubjectRequired(EmailTemplateKey key) => key == EmailTemplateKey.Default
        ? new Error(ErrorKind.Validation, "email_template_no_subject", "The default template has no subject.", "subject")
        : new Error(ErrorKind.Validation, "email_template_subject_required", "The subject is required.", "subject");

    public static Error UnknownPlaceholder(string field, string name, IReadOnlyList<string> allowed) => new(
        ErrorKind.Validation,
        "email_template_unknown_placeholder",
        $"Unknown placeholder {{{{{name}}}}}. Allowed: {string.Join(", ", allowed.Select(allowedName => $"{{{{{allowedName}}}}}"))}.",
        field);

    public static Error MissingPlaceholder(string name) => new(
        ErrorKind.Validation, "email_template_missing_placeholder", $"The body must contain {{{{{name}}}}}.", "body");
}
