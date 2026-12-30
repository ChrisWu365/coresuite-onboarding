using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;

/// <summary>A refusal of the activation as the outcome of one person, for the check and the bulk activation alike.</summary>
internal static class ActivationOutcomes
{
    private static readonly Dictionary<string, ActivationOutcome> Outcomes = new(StringComparer.Ordinal)
    {
        [CandidateErrors.NotFound.Code] = ActivationOutcome.NotFound,
        [Candidate.AlreadyConverted.Code] = ActivationOutcome.AlreadyActivated,
        [Candidate.RightToWorkExpired.Code] = ActivationOutcome.VisaExpired,
        [CandidateErrors.EmployeeEmailTaken.Code] = ActivationOutcome.EmailTaken,
        [CandidateErrors.FormerEmployeeRehired.Code] = ActivationOutcome.AlreadyRehired,
        // The state machine's own refusal: the status does not allow the activation.
        [DomainException.RuleCode] = ActivationOutcome.NotReady,
    };

    /// <summary>Throws for a refusal nobody mapped, rather than answer something that may be untrue.</summary>
    public static ActivationOutcome Of(Error refusal) =>
        Outcomes.TryGetValue(refusal.Code, out var outcome)
            ? outcome
            : throw new InvalidOperationException($"The activation refusal '{refusal.Code}' has no outcome.");
}
