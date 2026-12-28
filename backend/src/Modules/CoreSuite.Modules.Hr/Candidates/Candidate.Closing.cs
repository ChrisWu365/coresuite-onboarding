using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>What happened to a candidate who was closed after signing the agreement.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ClosingOutcome>))]
public enum ClosingOutcome
{
    /// <summary>The candidate withdrew.</summary>
    Withdrew,

    /// <summary>A condition of the offer was not met.</summary>
    ConditionNotMet,

    /// <summary>Entered in error or duplicate.</summary>
    EnteredInError,
}

/// <summary>How a withdrawing candidate told HR.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WithdrawalNotice>))]
public enum WithdrawalNotice
{
    Email,
    TextMessage,
    Phone,
    InPerson,
    Letter,
}

/// <summary>The condition of the offer that was not met.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OfferCondition>))]
public enum OfferCondition
{
    RightToWork,
    HsInduction,

    /// <summary>Another condition written in the agreement.</summary>
    Other,
}

/// <summary>Closing an application. The note of a closing is <see cref="ReviewNote"/>.</summary>
public sealed partial class Candidate
{
    /// <summary>Set only when the candidate was closed after signing.</summary>
    public ClosingOutcome? ClosingOutcome { get; private set; }

    /// <summary>The day the candidate told HR they withdrew (a New Zealand date).</summary>
    public DateOnly? WithdrewOn { get; private set; }

    public WithdrawalNotice? WithdrewBy { get; private set; }

    /// <summary>Personal information of the same kind as the work rights status, so encrypted like it (AC-10.9).</summary>
    public OfferCondition? UnmetCondition { get; private set; }

    /// <summary>True while the agreement is not signed: closing then needs a reason only.</summary>
    public bool ClosesWithReason => Machine.CanFire(CandidateTrigger.Close);

    /// <summary>True once the agreement is signed: closing then records an outcome.</summary>
    public bool ClosesWithOutcome => Machine.CanFire(CandidateTrigger.CloseSigned);

    /// <summary>The closing's encrypted column, appended to <see cref="ProtectedFields"/>.</summary>
    private static List<ProtectedField<Candidate>> ClosingFields() =>
    [
        new("unmet_condition", false, c => c.UnmetCondition?.ToString(),
            (c, value) => c.UnmetCondition = value is null ? null : Enum.Parse<OfferCondition>(value)),
    ];

    public void Close(string reason) => FireWithReason(CandidateTrigger.Close, reason);

    /// <summary>
    /// Closes a candidate who has signed. <paramref name="signedOn"/> and <paramref name="today"/> are New Zealand days;
    /// <paramref name="signedOn"/> is <c>null</c> for a candidate from before the agreement flow, who has no earliest day.
    /// <paramref name="inductionSigned"/> says whether the H&amp;S induction is on record: the status alone does not, because a data
    /// migration moved some candidates to <c>ReadyForActivation</c> without one.
    /// The signed agreement is not touched: this records what happened and ends nothing.
    /// </summary>
    public void CloseSigned(SignedClosing closing, DateOnly? signedOn, bool inductionSigned, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(closing);
        EnsureCanFire(CandidateTrigger.CloseSigned);
        if (closing.FieldErrors(today).FirstOrDefault() is { } error)
        {
            throw new DomainException(error);
        }

        if (closing.ToldOn < signedOn)
        {
            throw new DomainException(ClosingErrors.ToldBeforeSigning);
        }

        // A signed induction means that condition was met.
        if (closing.Condition == OfferCondition.HsInduction && inductionSigned)
        {
            throw new DomainException(ClosingErrors.InductionSigned);
        }

        Machine.Fire(CandidateTrigger.CloseSigned);
        (ClosingOutcome, WithdrewOn, WithdrewBy, UnmetCondition, ReviewNote) =
            (closing.Outcome, closing.ToldOn, closing.ToldBy, closing.Condition, closing.TrimmedNote);
    }
}
