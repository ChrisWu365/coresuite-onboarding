using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>Lifecycle of a candidate. Serialized by name in JSON and stored by name in the database.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CandidateStatus>))]
public enum CandidateStatus
{
    Draft,
    Submitted,
    PendingReview,
    ChangesRequested,
    Approved,
    Rejected,
}

public enum CandidateTrigger
{
    Submit,
    StartReview,
    RequestChanges,
    Approve,
    Reject,
    RegenerateLink,
    ResendLink,
}
