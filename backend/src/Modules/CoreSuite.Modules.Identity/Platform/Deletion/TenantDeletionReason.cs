using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>Why a company is deleted: a fixed list, so that the proof can hold no personal data.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TenantDeletionReason>))]
public enum TenantDeletionReason
{
    CompanyAsked,
    ContractEnded,
    TrialEnded,
    CreatedByMistake,
}

/// <summary>Where a deletion stands. Stored as text.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TenantDeletionStatus>))]
public enum TenantDeletionStatus
{
    Scheduled,
    Cancelled,

    /// <summary>The rows are gone; files are still being deleted.</summary>
    DeletingFiles,
    Completed,
}
