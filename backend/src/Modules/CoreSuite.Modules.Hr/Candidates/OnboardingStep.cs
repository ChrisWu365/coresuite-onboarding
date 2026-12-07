using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>The four saved steps of the candidate wizard; the fifth step, review, only submits.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OnboardingStep>))]
public enum OnboardingStep
{
    Identity,
    RightToWork,
    TaxAndBank,
    Health,
}

internal static class OnboardingErrors
{
    /// <summary>A rejected value of a step or of the invite; a 400 under <paramref name="field"/>.</summary>
    public static Error Invalid(string field, string message) => new(ErrorKind.Validation, "invalid_field", message, field);
}
