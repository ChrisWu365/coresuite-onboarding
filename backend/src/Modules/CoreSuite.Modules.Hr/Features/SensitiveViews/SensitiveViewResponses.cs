using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.SensitiveViews;

namespace CoreSuite.Modules.Hr.Features.SensitiveViews;

// Full values of one card each (slice 41). The show endpoints return them after writing the log entry; no detail response holds them.

/// <summary>The full date of birth and address.</summary>
public sealed record IdentityValues(DateOnly? DateOfBirth, string? Address);

/// <summary>The full visa expiry date.</summary>
public sealed record RightToWorkValues(DateOnly? VisaExpiryDate);

/// <summary>The full IRD number, tax code, KiwiSaver status and rate, and bank account.</summary>
public sealed record TaxAndBankValues(
    string? IrdNumber, string? TaxCode, KiwiSaverStatus? KiwiSaverStatus, decimal? KiwiSaverRate, string? BankAccount);

/// <summary>The full IP address and user agent of a signing.</summary>
public sealed record SignerEvidenceValues(string? IpAddress, string? UserAgent);

/// <summary>Which card of a candidate's personal details to show.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CandidatePersonalPart>))]
public enum CandidatePersonalPart
{
    Identity,
    RightToWork,
    TaxAndBank,

    /// <summary>The signer evidence of the signed agreement.</summary>
    Signature,

    /// <summary>The signer evidence of the signed H&amp;S acknowledgement.</summary>
    HsInduction,
}

/// <summary>Which card of an employee's personal details to show.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EmployeePersonalPart>))]
public enum EmployeePersonalPart
{
    PersonalDetails,
    RightToWork,
    TaxAndBank,
}

/// <summary>Why a candidate's pay rate is loaded: <c>Show</c> is the card, <c>Approve</c> the approval dialog.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PayRatePurpose>))]
public enum PayRatePurpose
{
    Show,
    Approve,
}

/// <summary>
/// Why an employee's personal details are loaded: <c>Show</c> is the card, <c>EditProfile</c> the "Edit employee" form,
/// <c>EditRightToWork</c> the "Right to work" form (accepted for the part <c>RightToWork</c> only).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<EmployeeViewPurpose>))]
public enum EmployeeViewPurpose
{
    Show,
    EditProfile,
    EditRightToWork,
}

/// <summary>The card to show. <c>Part</c> is required.</summary>
public sealed record ShowCandidatePersonalDetailsRequest([property: JsonRequired] CandidatePersonalPart Part);

/// <summary>The part of a candidate's personal details that was asked for is filled; the other parts are <c>null</c>.</summary>
public sealed record CandidatePersonalDetailsResponse(
    IdentityValues? Identity, RightToWorkValues? RightToWork, TaxAndBankValues? TaxAndBank, SignerEvidenceValues? Signature, SignerEvidenceValues? HsInduction);

/// <summary>Every health answer in full; <c>Health</c> is <c>null</c> when the candidate has not answered yet.</summary>
public sealed record CandidateHealthDetailsResponse(HealthDetail? Health);

/// <summary>Why the pay rate is loaded. <c>Purpose</c> is required.</summary>
public sealed record ShowPayRateRequest([property: JsonRequired] PayRatePurpose Purpose);

/// <summary>The candidate's pay rate; <c>null</c> while none is set.</summary>
public sealed record CandidatePayRateResponse(decimal? PayRate);

/// <summary>The card to show and why. Both are required.</summary>
public sealed record ShowEmployeePersonalDetailsRequest(
    [property: JsonRequired] EmployeePersonalPart Part, [property: JsonRequired] EmployeeViewPurpose Purpose);

/// <summary>The part that was asked for is filled; the other parts are <c>null</c>.</summary>
public sealed record EmployeePersonalDetailsResponse(IdentityValues? PersonalDetails, RightToWorkValues? RightToWork, TaxAndBankValues? TaxAndBank);

/// <summary>One time details were shown or a personal file or link was returned. Never holds a value.</summary>
/// <param name="Id">The entry; the last one of a page is the next page's <c>before</c>.</param>
/// <param name="ViewerEmail">The member's email at the time.</param>
/// <param name="Personal">The group <c>Personal</c> is covered.</param>
/// <param name="Health">The group <c>Health</c> is covered.</param>
/// <param name="Pay">The group <c>Pay</c> is covered.</param>
/// <param name="Item">The card ("Tax and bank details"), the kind of file or "Personal link".</param>
/// <param name="Purpose"><c>null</c> for a plain "Show".</param>
/// <param name="ViewedAt">UTC.</param>
/// <param name="AsCandidate">On an employee's list: the entry was written on the candidate record the employee came from.</param>
public sealed record SensitiveViewEntry(
    Guid Id, string ViewerEmail, bool Personal, bool Health, bool Pay, string Item, SensitiveViewPurpose? Purpose, DateTimeOffset ViewedAt, bool AsCandidate);

/// <summary>A page of the log, newest first, 20 entries; pass the last entry's id as <c>before</c> for the next page.</summary>
public sealed record SensitiveViewPage(IReadOnlyList<SensitiveViewEntry> Items, bool HasMore);
