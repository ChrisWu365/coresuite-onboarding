using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// Lifecycle of an onboarding candidate. Serialized by name in JSON and stored by name in the database. The candidate
/// enters <c>ContractSigned</c> by signing the agreement and <c>ReadyForActivation</c> by signing the H&amp;S declaration; <c>ReadyForActivation</c> becomes <c>Active</c> when HR activates the worker.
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
    Closed,
}

public enum CandidateTrigger
{
    Invite,
    Submit,
    AwaitReview,
    GenerateAgreement,
    RequestChanges,
    Close,
    CorrectInvitation,
    RegenerateLink,
    ResendLink,
    Activate,
    SignAgreement,
    CompleteInduction,
    CloseSigned,
}
