using System.Globalization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.ContractTemplates;

/// <summary>What is wrong with a <c>{{</c> or <c>}}</c> that is not a whole tag.</summary>
internal enum TagProblem
{
    None,

    /// <summary>A <c>{{</c> with no closing <c>}}</c> in the same paragraph.</summary>
    Unclosed,

    /// <summary>A <c>}}</c> that closes nothing.</summary>
    Stray,

    /// <summary>A <c>{{}}</c> with nothing (or only spaces) between the braces.</summary>
    Empty,
}

/// <summary>One <c>{{tag}}</c> (or one broken brace pair) found in a paragraph's text; <see cref="Name"/> is as written, trimmed.</summary>
internal readonly record struct TagToken(int Start, int Length, string Name, TagProblem Problem);

/// <summary>
/// The merge tags of a contract template: the whitelist, the mandatory ones, the scanner that finds them in text, the
/// check that turns a template's tags into one upload error, and the fixed sample values of a preview.
/// </summary>
internal static class MergeTags
{
    public const string LegalFullName = "legal_full_name";
    public const string PreferredName = "preferred_name";
    public const string ResidentialAddress = "residential_address";
    public const string JobRole = "job_role";
    public const string HourlyRate = "hourly_rate";
    public const string StartDate = "start_date";
    public const string IrdNumber = "ird_number";
    public const string AgreementDate = "agreement_date";

    /// <summary>Tags are lower-case; a tag written any other way is unknown.</summary>
    public static readonly IReadOnlySet<string> Whitelist = new HashSet<string>(StringComparer.Ordinal)
    {
        LegalFullName, PreferredName, ResidentialAddress, JobRole, HourlyRate, StartDate, IrdNumber, AgreementDate,
    };

    /// <summary>A template without every one of these cannot produce a usable agreement.</summary>
    public static readonly IReadOnlyList<string> Mandatory = [LegalFullName, HourlyRate, JobRole];

    /// <summary>The values a dry-run preview is merged with (AC-12.9).</summary>
    public static readonly IReadOnlyDictionary<string, string> Sample = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [LegalFullName] = "Jane Sample Doe",
        [PreferredName] = "Jane",
        [ResidentialAddress] = "12 Sample Street, Auckland 1010",
        [JobRole] = "Site Operator",
        [HourlyRate] = FormatRate(23.50m),
        [StartDate] = FormatDate(new DateOnly(2026, 12, 7)),
        [IrdNumber] = "49-091-850",
        [AgreementDate] = FormatDate(new DateOnly(2026, 12, 7)),
    };

    /// <summary>A rate as it reads in an agreement: <c>$23.50</c>, <c>$0.00</c>.</summary>
    public static string FormatRate(decimal rate) => rate.ToString("$0.00", CultureInfo.InvariantCulture);

    /// <summary>A date as it reads in an agreement: <c>7 December 2026</c>.</summary>
    public static string FormatDate(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// Finds every tag and every broken brace pair in one paragraph's text, in order. A tag must sit inside one
    /// paragraph; Word splitting it across runs is the caller's business, text across paragraphs is malformed.
    /// </summary>
    public static IReadOnlyList<TagToken> Scan(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var tokens = new List<TagToken>();
        var position = 0;
        while (position < text.Length)
        {
            var open = text.IndexOf("{{", position, StringComparison.Ordinal);
            var close = text.IndexOf("}}", position, StringComparison.Ordinal);
            if (close >= 0 && (open < 0 || close < open))
            {
                tokens.Add(new TagToken(close, 2, "}}", TagProblem.Stray));
                position = close + 2;
                continue;
            }

            if (open < 0)
            {
                break;
            }

            var end = text.IndexOf("}}", open + 2, StringComparison.Ordinal);
            var nextOpen = text.IndexOf("{{", open + 2, StringComparison.Ordinal);
            if (end < 0 || (nextOpen >= 0 && nextOpen < end))
            {
                tokens.Add(new TagToken(open, 2, "{{", TagProblem.Unclosed));
                position = open + 2;
                continue;
            }

            var name = text[(open + 2)..end].Trim();
            tokens.Add(new TagToken(open, end + 2 - open, name, name.Length == 0 ? TagProblem.Empty : TagProblem.None));
            position = end + 2;
        }

        return tokens;
    }

    /// <summary>The upload error for a template's tokens, or null when every tag is whitelisted, none is broken and the mandatory ones are present.</summary>
    public static Error? Check(IEnumerable<TagToken> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var all = tokens.ToList();
        var unknown = all.Where(token => token.Problem == TagProblem.None && !Whitelist.Contains(token.Name))
            .Select(token => "{{" + token.Name + "}}").Distinct(StringComparer.Ordinal).ToList();
        var malformed = all.Where(token => token.Problem != TagProblem.None).Select(token => token.Problem).Distinct().Order()
            .Select(problem => problem switch
            {
                TagProblem.Unclosed => "an unclosed '{{'",
                TagProblem.Stray => "a stray '}}'",
                _ => "an empty '{{}}'",
            }).ToList();
        var present = all.Where(token => token.Problem == TagProblem.None).Select(token => token.Name).ToHashSet(StringComparer.Ordinal);
        var missing = Mandatory.Where(tag => !present.Contains(tag)).Select(tag => "{{" + tag + "}}").ToList();

        var problems = new List<string>();
        if (unknown.Count > 0)
        {
            problems.Add("Unknown tags: " + string.Join(", ", unknown) + ".");
        }

        if (malformed.Count > 0)
        {
            problems.Add("Malformed tags: " + string.Join(", ", malformed) + ".");
        }

        if (missing.Count > 0)
        {
            problems.Add("Missing mandatory tags: " + string.Join(", ", missing) + ".");
        }

        return problems.Count == 0
            ? null
            : new Error(ErrorKind.Validation, "template_tags_invalid", string.Join(' ', problems), "file");
    }
}
