using System.Globalization;
using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>The history sentence of a closing after signing. It records what happened and never says that an agreement ended.</summary>
internal static class ClosingHistory
{
    /// <summary>What the history row holds: the unmet condition is left out. The history shows it from the candidate
    /// row, which is the one place it is stored.</summary>
    public static string Stored(Candidate candidate) => Sentence(candidate, condition: null);

    /// <summary>
    /// What the detail shows. A closing is final and happens once, so the candidate row is the record the condition is read from.
    /// </summary>
    public static string Shown(Candidate candidate) => Sentence(candidate, candidate.UnmetCondition);

    private static string Sentence(Candidate candidate, OfferCondition? condition)
    {
        var sentence = candidate.ClosingOutcome switch
        {
            ClosingOutcome.Withdrew => string.Create(
                CultureInfo.InvariantCulture, $"The candidate withdrew. They told HR on {candidate.WithdrewOn:d MMMM yyyy} {Way(candidate.WithdrewBy!.Value)}."),
            ClosingOutcome.ConditionNotMet => condition is { } unmet
                ? $"A condition of the offer was not met: {Words(unmet)}."
                : "A condition of the offer was not met.",
            ClosingOutcome.EnteredInError => "Entered in error or duplicate.",
            _ => throw new InvalidOperationException("The candidate was not closed with an outcome."),
        };
        return candidate.ReviewNote is { } note ? $"{sentence} Note: {note}" : sentence;
    }

    private static string Way(WithdrawalNotice notice) => notice switch
    {
        WithdrawalNotice.Email => "by email",
        WithdrawalNotice.TextMessage => "by text message",
        WithdrawalNotice.Phone => "by phone",
        WithdrawalNotice.InPerson => "in person",
        WithdrawalNotice.Letter => "by letter",
        _ => throw new ArgumentOutOfRangeException(nameof(notice)),
    };

    private static string Words(OfferCondition condition) => condition switch
    {
        OfferCondition.RightToWork => "right to work",
        OfferCondition.HsInduction => "H&S induction not completed",
        OfferCondition.Other => "another condition written in the agreement",
        _ => throw new ArgumentOutOfRangeException(nameof(condition)),
    };
}
