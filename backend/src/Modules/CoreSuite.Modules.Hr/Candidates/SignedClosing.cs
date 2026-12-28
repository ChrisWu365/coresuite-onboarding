using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>What HR recorded about a candidate who will not start although the agreement is signed.</summary>
public sealed record SignedClosing(
    ClosingOutcome Outcome, DateOnly? ToldOn = null, WithdrawalNotice? ToldBy = null, OfferCondition? Condition = null, string? Note = null)
{
    /// <summary>Shorter than a reason, so that the outcome and the note fit into one history entry.</summary>
    public const int NoteMaxLength = 500;

    /// <summary>The note as it is stored; <c>null</c> when there is none.</summary>
    public string? TrimmedNote => string.IsNullOrWhiteSpace(Note) ? null : Note.Trim();

    /// <summary>
    /// What is wrong with the request by itself, each error under its field. The one definition, used by the request validator and by
    /// <see cref="Candidate.CloseSigned"/>. The rules that need the stored record are in the entity.
    /// </summary>
    public IEnumerable<Error> FieldErrors(DateOnly today)
    {
        if (!Enum.IsDefined(Outcome))
        {
            yield return Invalid("outcome", "Unknown outcome.");
            yield break;
        }

        var withdrew = Outcome == ClosingOutcome.Withdrew;
        var unmet = Outcome == ClosingOutcome.ConditionNotMet;
        var errors = new[]
        {
            Field("toldOn", "The date they told HR", ToldOn is not null, withdrew),
            Field("toldBy", "How they told HR", ToldBy is not null, withdrew),
            Field("condition", "The condition", Condition is not null, unmet),
            ToldOn > today && withdrew ? Invalid("toldOn", "The date they told HR cannot be after today.") : null,
            ToldBy is { } by && !Enum.IsDefined(by) ? Invalid("toldBy", "Unknown way of telling HR.") : null,
            Condition is { } condition && !Enum.IsDefined(condition) ? Invalid("condition", "Unknown condition.") : null,
            TrimmedNote is null && (Outcome == ClosingOutcome.EnteredInError || (unmet && Condition == OfferCondition.Other))
                ? Invalid("note", "A note is required.")
                : null,
            TrimmedNote?.Length > NoteMaxLength ? Invalid("note", $"The note must be at most {NoteMaxLength} characters.") : null,
        };
        foreach (var error in errors.OfType<Error>())
        {
            yield return error;
        }
    }

    private static Error? Field(string field, string label, bool given, bool belongs) => (given, belongs) switch
    {
        (false, true) => Invalid(field, $"{label} is required."),
        (true, false) => Invalid(field, $"{label} does not belong to this outcome."),
        _ => null,
    };

    internal static Error Invalid(string field, string message) => new(ErrorKind.Validation, "closing_" + field, message, field);
}

/// <summary>Refusals of a closing that depend on the stored candidate.</summary>
public static class ClosingErrors
{
    public static readonly Error OutcomeRequired = SignedClosing.Invalid("outcome", "The candidate has signed the agreement. Choose what happened.");

    public static readonly Error NotSigned = SignedClosing.Invalid("outcome", "The candidate has not signed the agreement. Give a reason instead.");

    public static readonly Error ToldBeforeSigning =
        SignedClosing.Invalid("toldOn", "The date they told HR cannot be before the day they signed the agreement.");

    public static readonly Error InductionSigned =
        SignedClosing.Invalid("condition", "The candidate has signed the H&S induction. Choose another condition.");
}
