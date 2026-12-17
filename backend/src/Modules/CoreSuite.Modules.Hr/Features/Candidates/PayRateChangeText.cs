using CoreSuite.Modules.Hr.ContractTemplates;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>
/// The wording of the history entry that records a pay rate change at approval, with and without the amounts. Both live here so
/// the text written and the text shown to a member without <c>pay.read</c> cannot drift apart (AC-31.18).
/// </summary>
internal static class PayRateChangeText
{
    /// <summary>What a member without <c>pay.read</c> sees instead of any text of an approval that may state an amount.</summary>
    public const string WithoutAmounts = "Pay rate changed.";

    public static string Changed(decimal previous, decimal current) =>
        $"Pay rate changed from {MergeTags.FormatRate(previous)} to {MergeTags.FormatRate(current)}.";

    public static string Set(decimal rate) => $"Pay rate set to {MergeTags.FormatRate(rate)}.";
}
