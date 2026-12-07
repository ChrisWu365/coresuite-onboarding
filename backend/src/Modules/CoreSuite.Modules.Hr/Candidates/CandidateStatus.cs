using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// Lifecycle of an onboarding candidate. Serialized by name in JSON and stored by name in the database. Nothing
/// enters <see cref="ContractSigned"/> yet: signing, induction and activation arrive in later slices.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CandidateStatus>))]
public enum CandidateStatus
{
    /// <summary>Only while the entity is being created; never stored.</summary>
    Draft,
    Invited,
    DetailsSubmitted,
    PendingReview,
    ContractReady,
    ContractSigned,
    ReadyForActivation,
    Active,
    Rejected,
}

public enum CandidateTrigger
{
    Invite,
    Submit,
    AwaitReview,
    GenerateAgreement,
    RequestChanges,
    Reject,
    RegenerateLink,
    ResendLink,
    Convert,
}
