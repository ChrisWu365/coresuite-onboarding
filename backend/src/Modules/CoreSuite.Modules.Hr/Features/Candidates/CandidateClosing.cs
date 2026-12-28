using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>What happened to a candidate closed after signing the agreement. The agreement itself is not changed.</summary>
/// <param name="Outcome">What happened.</param>
/// <param name="WithdrewOn">For <c>Withdrew</c>: the day the candidate told HR; otherwise <c>null</c>.</param>
/// <param name="WithdrewBy">For <c>Withdrew</c>: how the candidate told HR; otherwise <c>null</c>.</param>
/// <param name="Condition">For <c>ConditionNotMet</c>: the condition that was not met; otherwise <c>null</c>.</param>
public sealed record CandidateClosing(ClosingOutcome Outcome, DateOnly? WithdrewOn, WithdrawalNotice? WithdrewBy, OfferCondition? Condition)
{
    internal static CandidateClosing? From(Candidate candidate) => candidate.ClosingOutcome is { } outcome
        ? new(outcome, candidate.WithdrewOn, candidate.WithdrewBy, candidate.UnmetCondition)
        : null;
}
