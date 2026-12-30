using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>A refusal of the activation as the outcome of one person, for the check and the bulk activation alike.</summary>
internal static class ActivationOutcomes
{
    public static ActivationOutcome Of(Error refusal)
    {
        var outcomes = new Dictionary<string, ActivationOutcome>(StringComparer.Ordinal)
        {
            [CandidateErrors.NotFound.Code] = ActivationOutcome.NotFound,
            [Candidate.AlreadyConverted.Code] = ActivationOutcome.AlreadyActivated,
            [Candidate.RightToWorkExpired.Code] = ActivationOutcome.VisaExpired,
            [CandidateErrors.EmployeeEmailTaken.Code] = ActivationOutcome.EmailTaken,
            [CandidateErrors.FormerEmployeeRehired.Code] = ActivationOutcome.AlreadyRehired,
        };
        // What is left is the state machine's own refusal.
        return outcomes.GetValueOrDefault(refusal.Code, ActivationOutcome.NotReady);
    }
}
