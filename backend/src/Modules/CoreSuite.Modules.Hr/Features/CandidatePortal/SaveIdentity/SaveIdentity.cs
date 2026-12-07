using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SaveIdentity;

/// <summary>Step 1: the candidate's legal names, date of birth, address, mobile phone and emergency contact.</summary>
public sealed record SaveIdentityRequest(
    string? LegalFirstName,
    string? LegalMiddleName,
    string? LegalLastName,
    DateOnly? DateOfBirth,
    string? Address,
    string? Phone,
    string? EmergencyContactName,
    string? EmergencyContactRelationship,
    string? EmergencyContactPhone)
{
    internal IdentityDetails ToDetails() => new(
        LegalFirstName, LegalMiddleName, LegalLastName, DateOfBirth, Address, Phone,
        EmergencyContactName, EmergencyContactRelationship, EmergencyContactPhone);
}

public sealed class SaveIdentityValidator : AbstractValidator<SaveIdentityRequest>
{
    public SaveIdentityValidator() => this.AddChecks(request => request.ToDetails().Check(WorkCalendar.Today(DateTimeOffset.UtcNow)));
}

public sealed class SaveIdentityHandler(PortalStepSaver saver)
{
    public Task<Result<StepSavedResponse>> HandleAsync(string token, SaveIdentityRequest request, CancellationToken ct) =>
        saver.SaveAsync(token, OnboardingStep.Identity, (candidate, now) => candidate.SaveIdentity(request.ToDetails(), now), ct);
}
