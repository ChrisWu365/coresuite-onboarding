using System.Globalization;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// The details of the NZ onboarding wizard (identity, right to work, tax and bank, health) and when they are complete.
/// Saving a step is not a status change: it is allowed exactly while the candidate may edit and the link is valid.
/// </summary>
public sealed partial class Candidate
{
    public const int LegalNameMaxLength = 100;
    public const int PreferredNameMaxLength = 100;
    public const int MaxAgeYears = 120;
    public const decimal MaxPayRate = 1000m;

    /// <summary>NZD per hour, the figure the recruiter offered. Not personal information, so it is not encrypted.</summary>
    public decimal? PayRate { get; private set; }

    public string? LegalFirstName { get; private set; }

    public string? LegalMiddleName { get; private set; }

    public string? LegalLastName { get; private set; }

    public WorkRightsStatus? WorkRightsStatus { get; private set; }

    public DateOnly? VisaExpiryDate { get; private set; }

    /// <summary>Always the 9-digit form.</summary>
    public string? IrdNumber { get; private set; }

    public string? TaxCode { get; private set; }

    public KiwiSaverStatus? KiwiSaverStatus { get; private set; }

    public decimal? KiwiSaverRate { get; private set; }

    /// <summary>Always the form <c>BB-BBBB-AAAAAAA-SSS</c>.</summary>
    public string? BankAccount { get; private set; }

    public HealthDeclarations? HealthDeclarations { get; private set; }

    /// <summary>The wizard's encrypted columns, appended to <see cref="ProtectedFields"/>.</summary>
    private static List<ProtectedField<Candidate>> OnboardingFields() =>
    [
        new("legal_first_name", false, c => c.LegalFirstName, (c, value) => c.LegalFirstName = value),
        new("legal_middle_name", false, c => c.LegalMiddleName, (c, value) => c.LegalMiddleName = value),
        new("legal_last_name", false, c => c.LegalLastName, (c, value) => c.LegalLastName = value),
        new("work_rights_status", false, c => c.WorkRightsStatus?.ToString(),
            (c, value) => c.WorkRightsStatus = value is null ? null : Enum.Parse<WorkRightsStatus>(value)),
        new("visa_expiry_date", false, c => c.VisaExpiryDate?.ToString(IsoDate, CultureInfo.InvariantCulture),
            (c, value) => c.VisaExpiryDate = value is null ? null : DateOnly.ParseExact(value, IsoDate, CultureInfo.InvariantCulture)),
        new("ird_number", false, c => c.IrdNumber, (c, value) => c.IrdNumber = value),
        new("tax_code", false, c => c.TaxCode, (c, value) => c.TaxCode = value),
        new("kiwisaver_status", false, c => c.KiwiSaverStatus?.ToString(),
            (c, value) => c.KiwiSaverStatus = value is null ? null : Enum.Parse<KiwiSaverStatus>(value)),
        new("kiwisaver_rate", false, c => c.KiwiSaverRate?.ToString(CultureInfo.InvariantCulture),
            (c, value) => c.KiwiSaverRate = value is null ? null : decimal.Parse(value, CultureInfo.InvariantCulture)),
        new("bank_account", false, c => c.BankAccount, (c, value) => c.BankAccount = value),
        new("health_declarations", false, c => c.HealthDeclarations?.ToJson(), (c, value) => c.HealthDeclarations = HealthDeclarations.FromJson(value)),
    ];

    /// <summary>The problem with a pay rate (NZD per hour, above 0, at most 1000, at most two decimals), or null.</summary>
    internal static Error? CheckPayRate(decimal payRate) => payRate <= 0 || payRate > MaxPayRate || decimal.Round(payRate, 2) != payRate
        ? OnboardingErrors.Invalid("payRate", $"Pay rate must be above 0 and at most {MaxPayRate:0} NZD per hour, with at most 2 decimals.")
        : null;

    public void SaveIdentity(IdentityDetails details, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);
        EnsureEditable(now);
        ThrowFirst(details.Check(WorkCalendar.Today(now)));
        LegalFirstName = IdentityDetails.Clean(details.LegalFirstName);
        LegalMiddleName = IdentityDetails.Clean(details.LegalMiddleName);
        LegalLastName = IdentityDetails.Clean(details.LegalLastName);
        DateOfBirth = details.DateOfBirth;
        Address = IdentityDetails.Clean(details.Address);
        Phone = IdentityDetails.Clean(details.Phone);
        EmergencyContactName = IdentityDetails.Clean(details.EmergencyContactName);
        EmergencyContactRelationship = IdentityDetails.Clean(details.EmergencyContactRelationship);
        EmergencyContactPhone = IdentityDetails.Clean(details.EmergencyContactPhone);
    }

    public void SaveRightToWork(WorkRightsStatus status, DateOnly? visaExpiryDate, DateTimeOffset now)
    {
        EnsureEditable(now);
        ThrowFirst([Enum.IsDefined(status) ? WorkRights.CheckExpiry(status, visaExpiryDate, WorkCalendar.Today(now)) : BadValue("status")]);
        WorkRightsStatus = status;
        VisaExpiryDate = visaExpiryDate;
    }

    public void SaveTaxAndBank(
        string? irdNumber, string? taxCode, KiwiSaverStatus kiwiSaverStatus, decimal? kiwiSaverRate, string? bankAccount, DateTimeOffset now)
    {
        EnsureEditable(now);
        ThrowFirst(CheckTaxAndBank(irdNumber, taxCode, kiwiSaverStatus, kiwiSaverRate, bankAccount));
        // The checks passed, so each value normalizes.
        NzIrdNumber.TryNormalize(irdNumber, out var ird);
        TaxCodes.TryNormalize(taxCode, out var code);
        NzBankAccount.TryNormalize(bankAccount, out var account);
        IrdNumber = ird;
        TaxCode = code;
        KiwiSaverStatus = kiwiSaverStatus;
        KiwiSaverRate = kiwiSaverRate;
        BankAccount = account;
    }

    public void SaveHealth(HealthDeclarations declarations, DateTimeOffset now)
    {
        EnsureEditable(now);
        ThrowFirst(HealthDeclarations.Check(declarations));
        HealthDeclarations = declarations.Trimmed();
    }

    /// <summary>Every problem of a tax and bank step, one per field, for a request validator and the entity alike.</summary>
    internal static IReadOnlyList<Error> CheckTaxAndBank(
        string? irdNumber, string? taxCode, KiwiSaverStatus kiwiSaverStatus, decimal? kiwiSaverRate, string? bankAccount)
    {
        List<Error?> errors =
        [
            NzIrdNumber.TryNormalize(irdNumber, out _) ? null : OnboardingErrors.Invalid("irdNumber", NzIrdNumber.InvalidMessage),
            TaxCodes.TryNormalize(taxCode, out _) ? null : OnboardingErrors.Invalid("taxCode", TaxCodes.InvalidMessage),
            Enum.IsDefined(kiwiSaverStatus) ? KiwiSaver.CheckRate(kiwiSaverStatus, kiwiSaverRate) : BadValue("kiwiSaverStatus"),
            NzBankAccount.TryNormalize(bankAccount, out _) ? null : OnboardingErrors.Invalid("bankAccount", NzBankAccount.InvalidMessage),
        ];
        return [.. errors.OfType<Error>()];
    }

    internal static Error BadValue(string field) => OnboardingErrors.Invalid(field, "This value is not allowed.");

    /// <summary>The steps whose details are all there; <paramref name="hasRightToWorkDocument"/> is whether the proof is uploaded.</summary>
    public IReadOnlyList<OnboardingStep> CompletedSteps(bool hasRightToWorkDocument, DateTimeOffset now)
    {
        var incomplete = MissingFields(hasRightToWorkDocument, WorkCalendar.Today(now)).Select(missing => missing.Step).ToHashSet();
        return [.. Enum.GetValues<OnboardingStep>().Where(step => !incomplete.Contains(step))];
    }

    /// <summary>
    /// The first thing submitting needs that is not there yet, as a 400 naming its field, or null when complete. A visa that
    /// lapsed after its step was saved counts as missing.
    /// </summary>
    public Error? FirstMissingField(bool hasRightToWorkDocument, DateTimeOffset now) =>
        MissingFields(hasRightToWorkDocument, WorkCalendar.Today(now)).Select(missing => OnboardingErrors.Invalid(missing.Field, missing.Message)).FirstOrDefault();

    /// <summary>
    /// Submits the details: the candidate becomes <see cref="CandidateStatus.DetailsSubmitted"/>, and
    /// <see cref="CandidateStatus.PendingReview"/> straight away when <see cref="NeedsReview"/> (otherwise the caller
    /// generates the agreement next). It takes no values: the wizard has stored them, and the submission is refused
    /// naming the first missing field (the only completeness check: callers need not run it first).
    /// </summary>
    public void Submit(DateTimeOffset now, bool hasRightToWorkDocument)
    {
        EnsureEditable(now);
        if (FirstMissingField(hasRightToWorkDocument, now) is { } missing)
        {
            throw new DomainException(missing);
        }

        Machine.Fire(CandidateTrigger.Submit);
        if (NeedsReview)
        {
            Machine.Fire(CandidateTrigger.AwaitReview);
        }

        ReviewNote = null;
        SubmittedAt = now.ToUniversalTime();
    }

    // In wizard order: this is also the order "first missing field" reports.
    private List<(OnboardingStep Step, string Field, string Message)> MissingFields(bool hasRightToWorkDocument, DateOnly today)
    {
        List<(OnboardingStep, string, string)> missing = [];
        void Need(OnboardingStep step, string field, string label, bool present)
        {
            if (!present)
            {
                missing.Add((step, field, $"{label} is required."));
            }
        }

        static bool Has(string? value) => !string.IsNullOrWhiteSpace(value);
        var visa = WorkRightsStatus is { } rights && WorkRights.RequiresVisaExpiry(rights);
        Need(OnboardingStep.Identity, "legalFirstName", "Legal first name", Has(LegalFirstName));
        Need(OnboardingStep.Identity, "legalLastName", "Legal last name", Has(LegalLastName));
        Need(OnboardingStep.Identity, "dateOfBirth", "Date of birth", DateOfBirth is not null);
        Need(OnboardingStep.Identity, "address", "Address", Has(Address));
        Need(OnboardingStep.Identity, "phone", "Mobile phone", Has(Phone));
        Need(OnboardingStep.Identity, "emergencyContactName", "Emergency contact name", Has(EmergencyContactName));
        Need(OnboardingStep.Identity, "emergencyContactRelationship", "Emergency contact relationship", Has(EmergencyContactRelationship));
        Need(OnboardingStep.Identity, "emergencyContactPhone", "Emergency contact phone", Has(EmergencyContactPhone));
        Need(OnboardingStep.RightToWork, "workRightsStatus", "Right to work status", WorkRightsStatus is not null);
        Need(OnboardingStep.RightToWork, "visaExpiryDate", "Visa expiry date", !visa || VisaExpiryDate is not null);
        if (visa && WorkRights.VisaExpiredOn(VisaExpiryDate, today))
        {
            missing.Add((OnboardingStep.RightToWork, "visaExpiryDate", "Visa expiry date must be today or later."));
        }

        if (visa && VisaExpiryDate is { } visaExpiry && WorkRights.IsTooFarAhead(visaExpiry, today))
        {
            missing.Add((OnboardingStep.RightToWork, "visaExpiryDate", WorkRights.ImplausibleExpiryMessage));
        }

        Need(OnboardingStep.RightToWork, "rightToWorkDocument", "A right-to-work document", hasRightToWorkDocument);
        Need(OnboardingStep.TaxAndBank, "irdNumber", "IRD number", Has(IrdNumber));
        Need(OnboardingStep.TaxAndBank, "taxCode", "Tax code", Has(TaxCode));
        Need(OnboardingStep.TaxAndBank, "kiwiSaverStatus", "KiwiSaver status", KiwiSaverStatus is not null);
        Need(OnboardingStep.TaxAndBank, "kiwiSaverRate", "KiwiSaver contribution rate",
            KiwiSaverStatus != Candidates.KiwiSaverStatus.Enrolled || KiwiSaverRate is not null);
        Need(OnboardingStep.TaxAndBank, "bankAccount", "Bank account number", Has(BankAccount));
        Need(OnboardingStep.Health, "health", "Health declarations", HealthDeclarations is not null);
        return missing;
    }

    private void EnsureEditable(DateTimeOffset now)
    {
        EnsureCanFire(CandidateTrigger.Submit);
        if (IsTokenExpired(now))
        {
            throw new DomainException("The submission link has expired.");
        }
    }

    private static void ThrowFirst(IEnumerable<Error?> errors)
    {
        if (errors.OfType<Error>().FirstOrDefault() is { } error)
        {
            throw new DomainException(error);
        }
    }
}
