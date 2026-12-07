using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

internal static class ValidatorChecks
{
    /// <summary>
    /// Reports every error the domain check finds, each under its own field, so the request validator and the entity share
    /// one definition of what a step accepts. A null entry is a check that passed.
    /// </summary>
    public static void AddChecks<T>(this AbstractValidator<T> validator, Func<T, IEnumerable<Error?>> check) =>
        validator.RuleFor(request => request).Custom((request, context) =>
        {
            foreach (var error in check(request).OfType<Error>())
            {
                context.AddFailure(error.Field!, error.Message);
            }
        });
}
