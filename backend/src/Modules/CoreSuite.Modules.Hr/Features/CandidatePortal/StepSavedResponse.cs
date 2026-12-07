using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

/// <summary>The wizard steps that are complete, answered after every saved step so the client knows where to go next.</summary>
public sealed record StepSavedResponse(IReadOnlyList<OnboardingStep> CompletedSteps);
