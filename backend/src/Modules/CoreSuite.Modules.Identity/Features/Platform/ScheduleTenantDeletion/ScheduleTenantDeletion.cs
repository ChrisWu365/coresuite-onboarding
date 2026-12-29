using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Platform.Deletion;
using FluentValidation;

namespace CoreSuite.Modules.Identity.Features.Platform.ScheduleTenantDeletion;

/// <summary>Ask for the deletion of a company.</summary>
/// <param name="CompanyName">The company's exact name, typed by hand.</param>
/// <param name="Reason">Why, from a fixed list.</param>
/// <param name="Code">A new code of the administrator's authenticator app.</param>
/// <param name="Version">The <c>version</c> the page was loaded with.</param>
public sealed record ScheduleTenantDeletionRequest(
    string CompanyName,
    [property: JsonRequired] TenantDeletionReason Reason,
    string Code,
    [property: JsonRequired] uint Version);

public sealed class ScheduleTenantDeletionValidator : AbstractValidator<ScheduleTenantDeletionRequest>
{
    public ScheduleTenantDeletionValidator()
    {
        RuleFor(request => request.CompanyName).NotEmpty().WithMessage("Type the company's name.");
        RuleFor(request => request.Reason).IsInEnum().WithMessage("Choose a reason.");
        RuleFor(request => request.Code).NotEmpty().WithMessage("Enter the code of your authenticator app.");
    }
}
