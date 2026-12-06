using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.EmailTemplates;

/// <summary>An unsaved edit, used by the preview and by the test email.</summary>
/// <param name="Subject">One line, at most 200 characters; omitted (<c>null</c>) for the default layout, required for every other template.</param>
/// <param name="Body">1 to 10,000 characters.</param>
public sealed record EmailTemplateDraftRequest(string? Subject, string Body);

public sealed class EmailTemplateDraftValidator : AbstractValidator<EmailTemplateDraftRequest>
{
    public EmailTemplateDraftValidator()
    {
        RuleFor(request => request.Subject).DraftSubject();
        RuleFor(request => request.Body).DraftBody();
    }
}

/// <summary>The checks a saved, previewed or test-sent template draft must pass; shared by those three slices.</summary>
internal static class EmailTemplateDraft
{
    /// <summary>
    /// The first problem with a draft, or <c>null</c>: a subject where there must be none (or none where one is needed), a
    /// placeholder the sender gives no value for, or a required placeholder missing from the body. These depend on the
    /// template, so the request validator (lengths only) cannot see them.
    /// </summary>
    public static Error? Check(EmailTemplateKey key, string? subject, string body)
    {
        var definition = EmailTemplateCatalog.Of(key);
        if (key == EmailTemplateKey.Default ? subject is not null : string.IsNullOrWhiteSpace(subject))
        {
            return EmailTemplateErrors.SubjectRequired(key);
        }

        foreach (var (field, text) in new[] { ("subject", subject), ("body", body) })
        {
            var unknown = EmailTemplateRenderer.PlaceholdersIn(text ?? string.Empty).FirstOrDefault(name => !definition.Allowed.Contains(name));
            if (unknown is not null)
            {
                return EmailTemplateErrors.UnknownPlaceholder(field, unknown, definition.Allowed);
            }
        }

        var present = EmailTemplateRenderer.PlaceholdersIn(body).ToHashSet();
        var missing = definition.Required.FirstOrDefault(name => !present.Contains(name));
        return missing is null ? null : EmailTemplateErrors.MissingPlaceholder(missing);
    }

    /// <summary>The subject is optional here (the default layout has none) and one line: a line break would end the email header.</summary>
    public static void DraftSubject<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(EmailTemplate.SubjectMaxLength)
            .WithMessage($"The subject must be at most {EmailTemplate.SubjectMaxLength} characters.")
            .Must(value => value is null || !value.Any(character => character is '\r' or '\n'))
            .WithMessage("The subject must be one line.");

    public static void DraftBody<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("The body is required.")
            .MaximumLength(EmailTemplate.BodyMaxLength).WithMessage($"The body must be at most {EmailTemplate.BodyMaxLength} characters.");
}
