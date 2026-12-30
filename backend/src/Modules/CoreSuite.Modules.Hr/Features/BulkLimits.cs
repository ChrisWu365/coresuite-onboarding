using FluentValidation;

namespace CoreSuite.Modules.Hr.Features;

/// <summary>The limits of actions on many records at once.</summary>
public static class BulkLimits
{
    public const int MaxPeople = 500;

    public const int MaxHsDocuments = 20;

    /// <summary>The most candidates one request activates; a check takes <see cref="MaxPeople"/>.</summary>
    public const int MaxActivations = 25;

    /// <summary>The chosen people of a bulk action: 1 to <paramref name="max"/> distinct ids.</summary>
    public static void BulkPeople<T>(this IRuleBuilder<T, Guid[]?> rule, string noun = "employee", int max = MaxPeople) =>
        rule.Custom((ids, context) =>
        {
            if (ids is not { Length: > 0 })
            {
                context.AddFailure($"Select at least one {noun}.");
            }
            else if (ids.Distinct().Count() > max)
            {
                context.AddFailure($"Select at most {max} {noun}s at a time.");
            }
        });
}
