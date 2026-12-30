using System.Text.Json.Serialization;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;

/// <summary>Activate several candidates, or check what would happen.</summary>
/// <param name="CandidateIds">Distinct candidates, duplicates are ignored: 1 to 500 for a check, 1 to 25 for an activation.</param>
/// <param name="ValidateOnly">When true, nothing is saved or queued and the answer says what would happen.</param>
public sealed record BulkActivateRequest(Guid[]? CandidateIds, [property: JsonRequired] bool ValidateOnly);

/// <summary>What happens, or would happen, to one candidate of a bulk activation.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ActivationOutcome>))]
public enum ActivationOutcome
{
    /// <summary>Activated; in a check: will be activated.</summary>
    Done,

    /// <summary>The candidate has an employee already.</summary>
    AlreadyActivated,

    /// <summary>Not <c>ReadyForActivation</c>.</summary>
    NotReady,

    /// <summary>The work visa has expired.</summary>
    VisaExpired,

    /// <summary>An employee with this email already exists.</summary>
    EmailTaken,

    /// <summary>The same email as another selected person, who comes first. A check only.</summary>
    SameEmail,

    /// <summary>The former employment to continue has been continued already.</summary>
    AlreadyRehired,

    /// <summary>Something this person needs was in use for too long.</summary>
    Busy,

    /// <summary>An unexpected error; nothing of this person was saved.</summary>
    Failed,

    /// <summary>An unexpected error; whether the person was activated could not be read.</summary>
    Unknown,

    /// <summary>The request ran out of time before this person. An activation only.</summary>
    NotTried,

    /// <summary>No such candidate in this company.</summary>
    NotFound,
}

/// <summary>One person of a bulk activation.</summary>
/// <param name="CandidateId">The id that was sent.</param>
/// <param name="FullName">Null when <paramref name="Outcome"/> is <c>NotFound</c>.</param>
/// <param name="Outcome">What happens to this person.</param>
public sealed record BulkActivationPerson(Guid CandidateId, string? FullName, ActivationOutcome Outcome);

/// <summary>The answer of a bulk activation.</summary>
/// <param name="DoneCount">People with the outcome <c>Done</c>.</param>
/// <param name="EmailCount">H&amp;S link emails queued; in a check: that would be queued.</param>
/// <param name="People">
/// Everyone sent, once. A check answers by name, unknown ids last; an activation in the order the ids were sent.
/// </param>
public sealed record BulkActivationResult(int DoneCount, int EmailCount, IReadOnlyList<BulkActivationPerson> People);

public sealed class BulkActivateValidator : AbstractValidator<BulkActivateRequest>
{
    public BulkActivateValidator() =>
        When(request => request.ValidateOnly, () => RuleFor(request => request.CandidateIds).BulkPeople("candidate"))
            .Otherwise(() => RuleFor(request => request.CandidateIds).BulkPeople("candidate", BulkLimits.MaxActivations));
}
