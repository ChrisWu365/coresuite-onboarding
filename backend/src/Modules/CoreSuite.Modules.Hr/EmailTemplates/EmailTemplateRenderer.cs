using System.Text.RegularExpressions;

namespace CoreSuite.Modules.Hr.EmailTemplates;

/// <summary>The wording of one email after its placeholders are filled in; <see cref="Subject"/> is <c>null</c> for the default layout.</summary>
internal sealed record RenderedEmail(string? Subject, string Body);

internal static partial class EmailTemplateRenderer
{
    [GeneratedRegex(@"\{\{([^{}]*)\}\}")]
    private static partial Regex PlaceholderPattern();

    /// <summary>Every <c>{{Name}}</c> in <paramref name="text"/> in order of appearance (names exactly as written, case-sensitive).</summary>
    public static IEnumerable<string> PlaceholdersIn(string text) =>
        PlaceholderPattern().Matches(text).Select(match => match.Groups[1].Value);

    /// <summary>
    /// Fills the placeholders in one pass: a value is inserted as plain text and never scanned again, so a candidate
    /// whose name is <c>{{Link}}</c> cannot make the email show the link. A name without a value stays as written.
    /// </summary>
    public static string Fill(string text, IReadOnlyDictionary<string, string> values) =>
        PlaceholderPattern().Replace(text, match => values.TryGetValue(match.Groups[1].Value, out var value) ? value : match.Value);

    /// <summary>
    /// The finished email: the subject and body are filled with <paramref name="values"/>, then the body goes into the
    /// layout as <c>{{Content}}</c> next to the recipient's <c>Name</c>. Trailing blank lines are dropped.
    /// </summary>
    public static RenderedEmail Compose(string? subject, string body, string layout, IReadOnlyDictionary<string, string> values)
    {
        var content = Fill(body, values).TrimEnd();
        var name = values.TryGetValue("Name", out var recipient) ? recipient : string.Empty;
        var company = values.TryGetValue(EmailTemplateCatalog.CompanyName, out var companyName) ? companyName : string.Empty;
        var layoutValues = new Dictionary<string, string> { ["Content"] = content, ["Name"] = name, [EmailTemplateCatalog.CompanyName] = company };
        return new RenderedEmail(subject is null ? null : Fill(subject, values), Fill(layout, layoutValues).TrimEnd());
    }
}
