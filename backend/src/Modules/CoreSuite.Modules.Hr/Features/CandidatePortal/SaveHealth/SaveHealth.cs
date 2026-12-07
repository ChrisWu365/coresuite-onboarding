using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SaveHealth;

/// <summary>Step 4: the five health declarations. No answer blocks the submission; HR follows some up.</summary>
public sealed record SaveHealthRequest(
    [property: JsonRequired] HealthAnswer CommunicableIllness,
    [property: JsonRequired] HealthAnswer SkinCondition,
    [property: JsonRequired] HealthAnswer Allergies,
    [property: JsonRequired] HealthAnswer ChillerFitness,
    [property: JsonRequired] HealthAnswer ManualLifting)
{
    internal HealthDeclarations ToDeclarations() => new(CommunicableIllness, SkinCondition, Allergies, ChillerFitness, ManualLifting);
}

public sealed class SaveHealthValidator : AbstractValidator<SaveHealthRequest>
{
    public SaveHealthValidator() => this.AddChecks(request => HealthDeclarations.Check(request.ToDeclarations()));
}

public sealed class SaveHealthHandler(PortalStepSaver saver)
{
    public Task<Result<StepSavedResponse>> HandleAsync(string token, SaveHealthRequest request, CancellationToken ct) =>
        saver.SaveAsync(token, OnboardingStep.Health, (candidate, now) => candidate.SaveHealth(request.ToDeclarations(), now), ct);
}
