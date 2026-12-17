using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>
/// What the wizard collected, as the administrator's candidate detail shows it. Everything is <c>null</c> until its step
/// is saved. A value of a withheld group (see <c>withheld</c> on the detail) is also <c>null</c>: <c>Personal</c> covers
/// the visa expiry date, <c>visaExpired</c> (true when that date is before today in New Zealand), the IRD number, tax code, KiwiSaver status and rate and the bank account;
/// <c>Health</c> covers <c>health</c>. The legal names and the work rights status are always shown. The candidate's own
/// form uses <c>OnboardingDetails</c>, which never withholds.
/// </summary>
public sealed record CandidateOnboardingDetail(
    string? LegalFirstName,
    string? LegalMiddleName,
    string? LegalLastName,
    WorkRightsStatus? WorkRightsStatus,
    DateOnly? VisaExpiryDate,
    bool? VisaExpired,
    string? IrdNumber,
    string? TaxCode,
    KiwiSaverStatus? KiwiSaverStatus,
    decimal? KiwiSaverRate,
    string? BankAccount,
    HealthDetail? Health)
{
    // Names and the work rights status stay visible to everyone who reads the record (AC-31.24).
    internal static CandidateOnboardingDetail From(OnboardingDetails full, DetailAccess access) => new(
        full.LegalFirstName,
        full.LegalMiddleName,
        full.LegalLastName,
        full.WorkRightsStatus,
        access.Personal ? full.VisaExpiryDate : null,
        access.Personal ? full.VisaExpired : null,
        access.Personal ? full.IrdNumber : null,
        access.Personal ? full.TaxCode : null,
        access.Personal ? full.KiwiSaverStatus : null,
        access.Personal ? full.KiwiSaverRate : null,
        access.Personal ? full.BankAccount : null,
        access.Health ? full.Health : null);
}
