using System.Text.Json;
using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

public enum HealthQuestion
{
    CommunicableIllness,
    SkinCondition,
    Allergies,
    ChillerFitness,
    ManualLifting,
}

/// <summary>One yes / no answer and the details that go with it.</summary>
public sealed record HealthAnswer([property: JsonRequired] bool Yes, string? Details);

/// <summary>The five health declarations of a food-manufacturing site. Stored encrypted, as JSON, in one column.</summary>
public sealed record HealthDeclarations(
    [property: JsonRequired] HealthAnswer CommunicableIllness,
    [property: JsonRequired] HealthAnswer SkinCondition,
    [property: JsonRequired] HealthAnswer Allergies,
    [property: JsonRequired] HealthAnswer ChillerFitness,
    [property: JsonRequired] HealthAnswer ManualLifting)
{
    public const int DetailsMaxLength = 500;

    /// <summary>
    /// The one rule for "HR should look at this answer": illness, skin condition or allergy answered yes, or fitness for
    /// chiller work or manual lifting answered no. Answers never block a submission. The frontend mirrors it in
    /// <c>features/hr/portal/health.ts</c>.
    /// </summary>
    public static bool NeedsFollowUp(HealthQuestion question, bool yes) =>
        question is HealthQuestion.ChillerFitness or HealthQuestion.ManualLifting ? !yes : yes;

    public HealthAnswer Answer(HealthQuestion question) => question switch
    {
        HealthQuestion.CommunicableIllness => CommunicableIllness,
        HealthQuestion.SkinCondition => SkinCondition,
        HealthQuestion.Allergies => Allergies,
        HealthQuestion.ChillerFitness => ChillerFitness,
        _ => ManualLifting,
    };

    internal string ToJson() => JsonSerializer.Serialize(this);

    internal static HealthDeclarations? FromJson(string? json) => json is null ? null : JsonSerializer.Deserialize<HealthDeclarations>(json);

    /// <summary>Every answer present, details at most 500 characters and given where the answer needs follow-up.</summary>
    internal static IReadOnlyList<Error> Check(HealthDeclarations? declarations)
    {
        var errors = new List<Error>();
        foreach (var question in Enum.GetValues<HealthQuestion>())
        {
            var field = JsonNamingPolicy.CamelCase.ConvertName(question.ToString());
            var answer = declarations?.Answer(question);
            if (answer is null)
            {
                errors.Add(OnboardingErrors.Invalid(field, "Answer yes or no."));
                continue;
            }

            var details = answer.Details?.Trim() ?? string.Empty;
            if (details.Length > DetailsMaxLength)
            {
                errors.Add(OnboardingErrors.Invalid($"{field}.details", $"Details must be at most {DetailsMaxLength} characters."));
            }
            else if (details.Length == 0 && NeedsFollowUp(question, answer.Yes))
            {
                errors.Add(OnboardingErrors.Invalid($"{field}.details", "Give details for this answer."));
            }
        }

        return errors;
    }

    /// <summary>The same answers with details trimmed (an empty text becomes none).</summary>
    internal HealthDeclarations Trimmed()
    {
        static HealthAnswer Clean(HealthAnswer answer) =>
            answer with { Details = string.IsNullOrWhiteSpace(answer.Details) ? null : answer.Details.Trim() };
        return new(Clean(CommunicableIllness), Clean(SkinCondition), Clean(Allergies), Clean(ChillerFitness), Clean(ManualLifting));
    }
}
