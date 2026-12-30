using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Features;

/// <summary>
/// A group of sensitive details that an administrator's detail response leaves out because the caller's role lacks the
/// permission that guards it. Each value is the name the response lists in <c>withheld</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<WithheldGroup>))]
public enum WithheldGroup
{
    /// <summary>The caller lacks <c>sensitive_data.read</c>: date of birth, address, visa expiry, IRD number, tax code, KiwiSaver, bank account and signer IP address are <c>null</c>.</summary>
    Personal,

    /// <summary>The caller lacks <c>health.read</c>: the <c>health</c> object is <c>null</c>.</summary>
    Health,

    /// <summary>The caller lacks <c>pay.read</c>: the pay rate is <c>null</c> and amounts in the history reason are replaced by "Pay rate changed.".</summary>
    Pay,

    /// <summary>The caller is limited to sites: documents, history, payroll and work rights, offboarding notes, the candidate id and links to other employments are <c>null</c> or empty.</summary>
    Records,

    /// <summary>The caller is limited to sites and the person has not started at one of them yet: phone and emergency contact are <c>null</c> until <c>contactFrom</c>.</summary>
    Contact,
}
