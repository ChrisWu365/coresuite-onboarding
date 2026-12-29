using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>
/// What the wizard collected, as the administrator's candidate detail shows it before "Show" (slice 41): no full value of the
/// groups <c>Personal</c> or <c>Health</c>. Everything is <c>null</c> until its step is saved. A value of a withheld group (see
/// <c>withheld</c> on the detail) is also <c>null</c>. <c>Personal</c> covers <c>visaExpiryMasked</c> (the year only),
/// <c>visaExpired</c> (true when the expiry date is before today in New Zealand, always false once the candidate is
/// <c>Active</c>: the employee's page tells from then on), <c>irdNumberMasked</c> (last 3 digits),
/// <c>taxCodeProvided</c>, <c>kiwiSaverProvided</c> and <c>bankAccountMasked</c> (last 4 digits); <c>Health</c> covers
/// <c>healthProvided</c> and <c>healthFollowUpCount</c> (answers HR should follow up). The full values come from
/// <c>POST api/admin/candidates/{id}/personal-details</c> and <c>health-details</c>. The legal names and the work rights status
/// are always shown. The candidate's own form uses <c>OnboardingDetails</c>, which never withholds.
/// </summary>
public sealed record CandidateOnboardingDetail(
    string? LegalFirstName,
    string? LegalMiddleName,
    string? LegalLastName,
    WorkRightsStatus? WorkRightsStatus,
    string? VisaExpiryMasked,
    bool? VisaExpired,
    string? IrdNumberMasked,
    bool? TaxCodeProvided,
    bool? KiwiSaverProvided,
    string? BankAccountMasked,
    bool? HealthProvided,
    int? HealthFollowUpCount)
{
    // Names and the work rights status stay visible to everyone who reads the record (AC-31.24).
    // Once activated, the employee's page tells whether the visa has expired: the candidate record is not corrected (AC-56.2).
    internal static CandidateOnboardingDetail From(OnboardingDetails full, DetailAccess access, bool activated) => new(
        full.LegalFirstName,
        full.LegalMiddleName,
        full.LegalLastName,
        full.WorkRightsStatus,
        access.Personal && full.VisaExpiryDate is { } visaExpiry ? SensitiveMask.Date(visaExpiry) : null,
        access.Personal ? full.VisaExpired && !activated : null,
        access.Personal && full.IrdNumber is { } ird ? SensitiveMask.Digits(ird, 3) : null,
        access.Personal ? full.TaxCode is not null : null,
        access.Personal ? full.KiwiSaverStatus is not null : null,
        access.Personal && full.BankAccount is { } bank ? SensitiveMask.Digits(bank, 4) : null,
        access.Health ? full.Health is not null : null,
        access.Health ? full.Health?.FollowUpCount() ?? 0 : null);
}
