using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features;

/// <summary>The rules the employee and candidate lists share (slice 52): the page size, what a query may ask and the search.</summary>
internal static class ListSearch
{
    public const int PageSize = 50;

    private const int MaxPage = 1_000_000;
    private const int MaxSearchLength = 254;

    /// <summary>The escape character of the patterns made here.</summary>
    public const string Escape = "\\";

    /// <summary>Why the query is refused; null when it is not.</summary>
    public static Error? Refusal(int page, string? search) =>
        page is < 1 or > MaxPage
            ? new Error(ErrorKind.Validation, "page_invalid", $"The page is a number from 1 to {MaxPage}.", "page")
            : search?.Trim().Length > MaxSearchLength
                ? new Error(ErrorKind.Validation, "search_too_long", $"Search text has at most {MaxSearchLength} characters.", "search")
                // PostgreSQL text cannot hold a NUL character: passing one on would be a server error.
                : search?.Contains('\0') == true
                    ? new Error(ErrorKind.Validation, "search_invalid", "Search text cannot hold a NUL character.", "search")
                    : null;

    /// <summary>The rows before the page asked for.</summary>
    public static int SkippedBy(int page) => (page - 1) * PageSize;

    /// <summary>
    /// The people whose name or position holds the text, ignoring case, or whose whole email address it is. Addresses are
    /// encrypted, so they are matched by their blind index only and nothing is decrypted to search.
    /// </summary>
    /// <remarks><typeparamref name="TPerson"/> has the columns both <c>Candidate</c> and <c>Employee</c> have.</remarks>
    public static IQueryable<TPerson> Matching<TPerson>(this IQueryable<TPerson> people, string? search, IFieldProtector protector)
        where TPerson : class
    {
        var text = search?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return people;
        }

        var pattern = PatternOf(text);
        var fingerprint = text.Contains('@') ? protector.FingerprintOf(text) : null;
        return people.Where(person =>
            EF.Functions.ILike(EF.Property<string>(person, "FullName"), pattern, Escape)
            || EF.Functions.ILike(EF.Property<string>(person, "PositionTitle"), pattern, Escape)
            || (fingerprint != null && EF.Property<string>(person, PersonEmails.IndexColumn) == fingerprint));
    }

    /// <summary>The LIKE pattern of a part of a value, for <see cref="Escape"/>.</summary>
    public static string PatternOf(string text) => $"%{Escaped(text)}%";

    /// <summary>
    /// The LIKE patterns of a word of a value starting with the text: at the beginning, or after a space, hyphen,
    /// apostrophe or opening bracket (AC-59.7).
    /// </summary>
    public static (string First, string Space, string Hyphen, string Apostrophe, string Quote, string Bracket) WordStartsOf(string text)
    {
        var start = $"{Escaped(text)}%";
        return (start, $"% {start}", $"%-{start}", $"%'{start}", $"%\u2019{start}", $"%({start}");
    }

    // The wildcard characters of LIKE are ordinary characters of a name.
    private static string Escaped(string text) =>
        text.Replace(Escape, Escape + Escape).Replace("%", Escape + "%").Replace("_", Escape + "_");

    /// <summary>
    /// The collation names are ordered by: alphabetical whatever the case, a macron letter beside its plain letter. The
    /// server image's default collation orders by byte value.
    /// </summary>
    public const string NameCollation = "und-x-icu";
}
