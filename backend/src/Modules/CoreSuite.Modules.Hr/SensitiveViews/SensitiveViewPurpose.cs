using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.SensitiveViews;

/// <summary>
/// Why details were shown when it was not a plain "Show" (slice 41). A plain "Show" is stored as no purpose at all; the log
/// returns the same values.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SensitiveViewPurpose>))]
public enum SensitiveViewPurpose
{
    /// <summary>The pay rate was loaded into the approval dialog.</summary>
    Approve,

    /// <summary>The personal details were loaded into the "Edit employee" form.</summary>
    EditProfile,

    /// <summary>The visa expiry date was loaded into the "Right to work" form.</summary>
    EditRightToWork,
}
