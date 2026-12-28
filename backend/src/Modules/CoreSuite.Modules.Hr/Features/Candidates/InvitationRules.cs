using CoreSuite.Modules.Hr.Candidates;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>The field rules of an invitation, shared by the invite and its correction.</summary>
internal static class InvitationRules
{
    public static void PreferredName<T>(this IRuleBuilderInitial<T, string> rule) => rule
        .NotEmpty().WithMessage("Preferred name is required.")
        .MaximumLength(Candidate.PreferredNameMaxLength).WithMessage($"Preferred name must be at most {Candidate.PreferredNameMaxLength} characters.");

    public static void CandidateEmail<T>(this IRuleBuilderInitial<T, string> rule) => rule
        .Cascade(CascadeMode.Stop)
        .NotEmpty().WithMessage("Email is required.")
        .MaximumLength(Candidate.EmailMaxLength).WithMessage($"Email must be at most {Candidate.EmailMaxLength} characters.")
        .EmailAddress().WithMessage("Email must be a valid email address.");

    public static void JobRole<T>(this IRuleBuilderInitial<T, string> rule) => rule
        .NotEmpty().WithMessage("Job role is required.")
        .MaximumLength(Candidate.PositionTitleMaxLength)
        .WithMessage($"Job role must be at most {Candidate.PositionTitleMaxLength} characters.");

    // Whether a pay rate is required depends on the caller (pay.read), so the handler decides that; only the range is checked here.
    public static void PayRateInRange<T>(this IRuleBuilderInitial<T, decimal?> rule) => rule
        .Custom((payRate, context) =>
        {
            if (payRate is { } rate && Candidate.CheckPayRate(rate) is { } error)
            {
                context.AddFailure(error.Message);
            }
        });
}
