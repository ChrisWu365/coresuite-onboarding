using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SaveRightToWork;

/// <summary>Step 2: why the candidate may work in New Zealand. The proof document is uploaded separately.</summary>
public sealed record SaveRightToWorkRequest([property: JsonRequired] WorkRightsStatus Status, DateOnly? VisaExpiryDate);

public sealed class SaveRightToWorkValidator : AbstractValidator<SaveRightToWorkRequest>
{
    public SaveRightToWorkValidator() => this.AddChecks(request => [
        Enum.IsDefined(request.Status)
            ? WorkRights.CheckExpiry(request.Status, request.VisaExpiryDate, WorkCalendar.Today(DateTimeOffset.UtcNow))
            : Candidate.BadValue("status"),
    ]);
}

public sealed class SaveRightToWorkHandler(PortalStepSaver saver)
{
    public Task<Result<StepSavedResponse>> HandleAsync(string token, SaveRightToWorkRequest request, CancellationToken ct) =>
        saver.SaveAsync(token, OnboardingStep.RightToWork, (candidate, now) => candidate.SaveRightToWork(request.Status, request.VisaExpiryDate, now), ct);
}
