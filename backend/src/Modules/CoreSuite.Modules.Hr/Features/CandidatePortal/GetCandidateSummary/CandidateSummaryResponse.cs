using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;

/// <summary>A health answer as the candidate sees it again: Yes or No, never the free-text details.</summary>
public sealed record HealthSummary(
    bool CommunicableIllness, bool SkinCondition, bool Allergies, bool ChillerFitness, bool ManualLifting);

/// <summary>A document the candidate uploaded: its name and date only.</summary>
public sealed record SummaryDocument(string DocumentTypeCode, string OriginalFileName, DateTimeOffset UploadedAt);

/// <summary>
/// The read-only view of a finished candidate. It is built field by field, never from the form response, so a full
/// IRD number, bank account or health detail cannot reach the wire: only <see cref="IrdNumberLast3"/> and
/// <see cref="BankAccountLast4"/> exist. A <c>null</c> member means the candidate never provided it.
/// <c>HasSignedAgreement</c> tells the page to offer the signed agreement download (<c>agreement/signed</c>),
/// <c>HasSignedHsAcknowledgement</c> the signed H&amp;S acknowledgement download (<c>hs-acknowledgement/signed</c>).
/// </summary>
public sealed record CandidateSummaryResponse(
    string FullName,
    string PositionTitle,
    CandidateStatus Status,
    DateTimeOffset? SubmittedAt,
    string? LegalFirstName,
    string? LegalMiddleName,
    string? LegalLastName,
    DateOnly? DateOfBirth,
    string? Phone,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship,
    WorkRightsStatus? WorkRightsStatus,
    DateOnly? VisaExpiryDate,
    string? IrdNumberLast3,
    string? TaxCode,
    KiwiSaverStatus? KiwiSaverStatus,
    decimal? KiwiSaverRate,
    string? BankAccountLast4,
    HealthSummary? Health,
    IReadOnlyList<SummaryDocument> Documents,
    bool HasSignedAgreement,
    bool HasSignedHsAcknowledgement)
{
    internal static CandidateSummaryResponse From(
        Candidate candidate, IReadOnlyList<DocumentResponse> documents, bool hasSignedAgreement = false,
        bool hasSignedHsAcknowledgement = false) => new(
        candidate.FullName,
        candidate.PositionTitle,
        candidate.Status,
        candidate.SubmittedAt,
        candidate.LegalFirstName,
        candidate.LegalMiddleName,
        candidate.LegalLastName,
        candidate.DateOfBirth,
        candidate.Phone,
        candidate.Address,
        candidate.EmergencyContactName,
        candidate.EmergencyContactPhone,
        candidate.EmergencyContactRelationship,
        candidate.WorkRightsStatus,
        candidate.VisaExpiryDate,
        LastDigits(candidate.IrdNumber, 3),
        candidate.TaxCode,
        candidate.KiwiSaverStatus,
        candidate.KiwiSaverRate,
        LastDigits(candidate.BankAccount, 4),
        candidate.HealthDeclarations is { } health ? new HealthSummary(
            health.CommunicableIllness.Yes, health.SkinCondition.Yes, health.Allergies.Yes, health.ChillerFitness.Yes, health.ManualLifting.Yes) : null,
        // Only what the candidate uploaded themselves; documents HR added (contracts) are not theirs to list.
        [.. documents
            .Where(document => DocumentTypeIds.AllowedForCandidates.Contains(document.DocumentTypeId))
            .Select(document => new SummaryDocument(document.DocumentTypeCode, document.OriginalFileName, document.CreatedAt))],
        hasSignedAgreement,
        hasSignedHsAcknowledgement);

    /// <summary>The last <paramref name="count"/> digits of a stored number (separators ignored), or null when none is stored.</summary>
    internal static string? LastDigits(string? value, int count)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 0 ? null : digits[Math.Max(0, digits.Length - count)..];
    }
}
