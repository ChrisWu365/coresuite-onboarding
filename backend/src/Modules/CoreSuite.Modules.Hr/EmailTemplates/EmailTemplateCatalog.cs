using System.Collections.Frozen;

namespace CoreSuite.Modules.Hr.EmailTemplates;

/// <summary>What the application knows about each predefined template; the one place its wording lives (seed and reset).</summary>
/// <param name="Key">Which email.</param>
/// <param name="Name">The name an admin sees.</param>
/// <param name="Subject">The predefined subject, <c>null</c> for the default layout.</param>
/// <param name="Body">The predefined body, without the greeting (the default layout adds it).</param>
/// <param name="Allowed">The placeholders the sender provides values for.</param>
/// <param name="Required">Placeholders the body must contain.</param>
/// <param name="Sample">Values for the preview and the test email.</param>
internal sealed record EmailTemplateDefinition(
    EmailTemplateKey Key,
    string Name,
    string? Subject,
    string Body,
    IReadOnlyList<string> Allowed,
    IReadOnlyList<string> Required,
    IReadOnlyDictionary<string, string> Sample);

internal static class EmailTemplateCatalog
{
    // Same format everywhere a link's expiry is shown in an email.
    public const string ExpiresAtFormat = "d MMMM yyyy HH:mm 'UTC'";

    /// <summary>The company's name, a placeholder every template may use (AC-34.22); the sender fills it from the tenant, never from the caller.</summary>
    public const string CompanyName = "CompanyName";

    private const string LinkLines = "{{Link}}\n\nThe link expires on {{ExpiresAt}}. Do not share it with anyone.";

    private static readonly FrozenDictionary<EmailTemplateKey, EmailTemplateDefinition> Definitions = new[]
    {
        new EmailTemplateDefinition(
            EmailTemplateKey.Invitation,
            "Employee onboarding invitation",
            "Please complete your candidate details",
            "Please complete your details for the position \"{{Position}}\" using this personal link:\n\n" + LinkLines,
            ["Name", "Position", "Link", "ExpiresAt"],
            ["Link"],
            new Dictionary<string, string>
            {
                ["Name"] = "Alex Taylor",
                ["Position"] = "Warehouse Operator",
                ["Link"] = "https://example.com/onboard/sample-link",
                ["ExpiresAt"] = "31 December 2026 12:00 UTC",
            }),
        new EmailTemplateDefinition(
            EmailTemplateKey.ContractNotification,
            "Contract notification",
            "Your employment contract: {{ContractTitle}}",
            "Please find your employment contract \"{{ContractTitle}}\" attached.\n\n{{Deadline}}",
            ["Name", "ContractTitle", "Deadline"],
            [],
            new Dictionary<string, string>
            {
                ["Name"] = "Alex Taylor",
                ["ContractTitle"] = "Employment agreement",
                ["Deadline"] = "Please return it signed by 31 December 2026.",
            }),
        new EmailTemplateDefinition(
            EmailTemplateKey.HsNotification,
            "H&S notification",
            "Your health and safety documents",
            "Please read and acknowledge your health and safety documents using this personal link:\n\n" + LinkLines,
            ["Name", "Link", "ExpiresAt"],
            ["Link"],
            new Dictionary<string, string>
            {
                ["Name"] = "Alex Taylor",
                ["Link"] = "https://example.com/hs/sample-link",
                ["ExpiresAt"] = "31 December 2026 12:00 UTC",
            }),
        new EmailTemplateDefinition(
            EmailTemplateKey.LinkResent,
            "Link resent",
            "Your new personal link",
            "You asked for a new link because the previous one expired. Please continue with your details using this personal link:\n\n" + LinkLines,
            ["Name", "Link", "ExpiresAt"],
            ["Link"],
            new Dictionary<string, string>
            {
                ["Name"] = "Alex Taylor",
                ["Link"] = "https://example.com/onboard/sample-link",
                ["ExpiresAt"] = "31 December 2026 12:00 UTC",
            }),
        new EmailTemplateDefinition(
            EmailTemplateKey.AgreementReady,
            "Agreement ready",
            "Your employment agreement is ready",
            "Your details have been checked and your employment agreement is ready to read. Please continue using this personal link:\n\n" + LinkLines,
            ["Name", "Link", "ExpiresAt"],
            ["Link"],
            new Dictionary<string, string>
            {
                ["Name"] = "Alex Taylor",
                ["Link"] = "https://example.com/onboard/sample-link",
                ["ExpiresAt"] = "31 December 2026 12:00 UTC",
            }),
        new EmailTemplateDefinition(
            EmailTemplateKey.AgreementSigned,
            "Agreement signed",
            "Your signed employment agreement",
            "Thank you for signing your employment agreement. A copy of the signed agreement, including its Certificate of Completion, is attached for your records.",
            ["Name"],
            [],
            new Dictionary<string, string>
            {
                ["Name"] = "Alex Taylor",
            }),
        new EmailTemplateDefinition(
            EmailTemplateKey.OnboardingComplete,
            "Onboarding complete",
            "Your onboarding is complete",
            "Thank you for completing your onboarding. Your signed employment agreement, your signed Health and Safety acknowledgement and the Health and Safety documents you read are attached for your records.",
            ["Name"],
            [],
            new Dictionary<string, string>
            {
                ["Name"] = "Alex Taylor",
            }),
        new EmailTemplateDefinition(
            EmailTemplateKey.ChangesRequested,
            "Changes requested",
            "Please update your details",
            "We checked your details and need you to change something:\n\n{{Reason}}\n\nPlease correct your details and submit them again using this personal link:\n\n" + LinkLines,
            ["Name", "Reason", "Link", "ExpiresAt"],
            ["Reason", "Link"],
            new Dictionary<string, string>
            {
                ["Name"] = "Alex Taylor",
                ["Reason"] = "Please upload a clearer photo of your passport.",
                ["Link"] = "https://example.com/onboard/sample-link",
                ["ExpiresAt"] = "31 December 2026 12:00 UTC",
            }),
        new EmailTemplateDefinition(
            EmailTemplateKey.Default,
            "Default",
            null,
            // Sign-off and footer (AC-20.1, AC-34.22): the company signs, and the EMAIL_FROM inbox is not monitored, so the footer promises no reply.
            "Hello {{Name}},\n\n{{Content}}\n\nKind regards,\n{{CompanyName}}\n\n"
            + "You received this email because your onboarding has been started. If you did not expect it, please ignore it and do not use the link.",
            ["Content", "Name"],
            ["Content"],
            new Dictionary<string, string>
            {
                ["Name"] = "Alex Taylor",
                ["Content"] = "This is where the text of each email appears.",
            }),
    }.Select(WithCompanyName).ToFrozenDictionary(definition => definition.Key);

    // One place gives every template the placeholder and its sample, so a new template cannot forget it.
    private static EmailTemplateDefinition WithCompanyName(EmailTemplateDefinition definition) => definition with
    {
        Allowed = [.. definition.Allowed, CompanyName],
        Sample = new Dictionary<string, string>(definition.Sample) { [CompanyName] = "Harbour Crew" },
    };

    public static IEnumerable<EmailTemplateDefinition> All => Definitions.Values;

    public static EmailTemplateDefinition Of(EmailTemplateKey key) => Definitions[key];

    /// <summary>The key named by the route segment (case-insensitive, names only: a number never selects a key).</summary>
    public static bool TryParse(string? name, out EmailTemplateKey key)
    {
        foreach (var definition in Definitions.Values)
        {
            if (string.Equals(definition.Key.ToString(), name, StringComparison.OrdinalIgnoreCase))
            {
                key = definition.Key;
                return true;
            }
        }

        key = default;
        return false;
    }
}
