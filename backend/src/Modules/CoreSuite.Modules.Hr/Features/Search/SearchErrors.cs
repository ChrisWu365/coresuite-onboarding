using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Search;

internal static class SearchErrors
{
    /// <summary>The fewest characters the global search takes, after trimming (AC-59.6).</summary>
    public const int MinLength = 2;

    public static readonly Error TooShort = new(
        ErrorKind.Validation, "search_too_short", $"Search text has at least {MinLength} characters.", "search");
}
