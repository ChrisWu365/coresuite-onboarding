using CoreSuite.Modules.Hr.Candidates;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates;

internal static class ReviewRules
{
    /// <summary>The reason of a request for changes or a closing: it is shown to the candidate or kept on record.</summary>
    public static void ReviewReason<T>(this IRuleBuilderInitial<T, string> rule) => rule
        .NotEmpty().WithMessage("Reason is required.")
        .MaximumLength(Candidate.ReviewNoteMaxLength).WithMessage($"Reason must be at most {Candidate.ReviewNoteMaxLength} characters.");
}
