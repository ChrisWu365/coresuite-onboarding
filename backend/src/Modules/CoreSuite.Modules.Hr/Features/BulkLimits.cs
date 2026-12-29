using FluentValidation;

namespace CoreSuite.Modules.Hr.Features;

/// <summary>The limits of actions on many records at once.</summary>
public static class BulkLimits
{
    public const int MaxPeople = 500;

    public const int MaxHsDocuments = 20;

    /// <summary>The chosen people of a bulk action: 1 to <see cref="MaxPeople"/> distinct ids.</summary>
    public static void BulkPeople<T>(this IRuleBuilder<T, Guid[]?> rule) =>
        rule.Custom((ids, context) =>
        {
            if (ids is not { Length: > 0 })
            {
                context.AddFailure("Select at least one employee.");
            }
            else if (ids.Distinct().Count() > MaxPeople)
            {
                context.AddFailure($"Select at most {MaxPeople} employees at a time.");
            }
        });
}
