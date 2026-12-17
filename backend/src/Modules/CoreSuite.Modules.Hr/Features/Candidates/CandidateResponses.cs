using CoreSuite.SharedKernel;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Documents;

namespace CoreSuite.Modules.Hr.Features.Candidates;

public sealed record CandidateSummary(
    Guid Id,
    string FullName,
    string Email,
    string PositionTitle,
    CandidateStatus Status,
    DateTimeOffset TokenExpiresAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset CreatedAt)
{
    internal static CandidateSummary From(Candidate candidate) => new(
        candidate.Id,
        candidate.FullName,
        candidate.Email,
        candidate.PositionTitle,
        candidate.Status,
        candidate.TokenExpiresAt,
        candidate.SubmittedAt,
        candidate.CreatedAt);
}

public sealed record CandidateHistoryEntry(
    string Action, string? FromStatus, string? ToStatus, string? Reason, string Actor, DateTimeOffset OccurredAt)
{
    // The reason of an approval is the one text that can state a pay rate (ApproveHandler); the other reasons are typed by HR.
    internal static CandidateHistoryEntry From(AuditLog log, DetailAccess access) => new(
        log.Action, log.FromStatus, log.ToStatus,
        !access.Pay && log.Action == CandidateAuditActions.Approved && log.Reason is not null ? PayRateChangeText.WithoutAmounts : log.Reason,
        log.Actor, log.OccurredAt);
}

/// <summary>
/// A candidate detail. <c>Withheld</c> lists every group of details the caller's role may not read (empty for full access);
/// the values of those groups are <c>null</c>: <c>Personal</c> (no <c>sensitive_data.read</c>) the date of birth, address,
/// visa, IRD, tax, KiwiSaver and bank details and the signer IP addresses, <c>Health</c> (no <c>health.read</c>) the
/// <c>health</c> object, <c>Pay</c> (no <c>pay.read</c>) the <c>payRate</c>, and the amounts in the history reason of an
/// approval, which then reads "Pay rate changed.". Names, work rights status, phone, emergency contacts, file names and
/// notes typed by HR are always shown.
/// </summary>
public sealed record CandidateDetail(
    Guid Id,
    string FullName,
    string Email,
    string PositionTitle,
    CandidateStatus Status,
    DateTimeOffset TokenExpiresAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset CreatedAt,
    DateOnly? DateOfBirth,
    string? Phone,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship,
    string? ReviewNote,
    Guid? ConvertedEmployeeId,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<CandidateHistoryEntry> History,
    IReadOnlyList<DocumentResponse> Documents,
    decimal? PayRate,
    CandidateOnboardingDetail Onboarding,
    DateOnly? StartDate,
    bool RequireReviewBeforeContract,
    LockedTemplate? ContractTemplate,
    IReadOnlyList<LockedHsVersion> HsDocuments,
    CandidateAgreement? Agreement,
    CandidateSignatureResponse? Signature,
    CandidateInduction? Induction,
    PreviousEmploymentInfo? PreviousEmployment,
    IReadOnlyList<WithheldGroup> Withheld)
{
    internal static CandidateDetail From(
        Candidate candidate, IEnumerable<AuditLog> history, IReadOnlyList<DocumentResponse> documents, CandidateAgreementInfo agreement,
        PreviousEmploymentInfo? previousEmployment, DetailAccess access) => new(
        candidate.Id,
        candidate.FullName,
        candidate.Email,
        candidate.PositionTitle,
        candidate.Status,
        candidate.TokenExpiresAt,
        candidate.SubmittedAt,
        candidate.CreatedAt,
        access.Personal ? candidate.DateOfBirth : null,
        candidate.Phone,
        access.Personal ? candidate.Address : null,
        candidate.EmergencyContactName,
        candidate.EmergencyContactPhone,
        candidate.EmergencyContactRelationship,
        candidate.ReviewNote,
        candidate.ConvertedEmployeeId,
        candidate.UpdatedAt,
        [.. history.Select(log => CandidateHistoryEntry.From(log, access))],
        documents,
        access.Pay ? candidate.PayRate : null,
        CandidateOnboardingDetail.From(OnboardingDetails.From(candidate, DateTimeOffset.UtcNow), access),
        candidate.StartDate,
        candidate.RequireReviewBeforeContract,
        agreement.Template,
        agreement.HsDocuments,
        agreement.Agreement,
        agreement.Signature is { } signature && !access.Personal ? signature with { IpAddress = null } : agreement.Signature,
        agreement.Induction is { } induction && !access.Personal ? induction with { IpAddress = null } : agreement.Induction,
        previousEmployment,
        access.Withheld());
}

/// <summary>
/// The candidate's most recent ended employment, found by email address. <c>EndDate</c> is the date that employment
/// ended, <c>null</c> while not set.
/// </summary>
public sealed record PreviousEmploymentInfo(Guid Id, string FullName, DateOnly? EndDate);

/// <summary>
/// The only response that carries the submission link. The token in <c>SubmissionUrl</c> is not stored,
/// so it cannot be shown again; a lost link is replaced by regenerating it. <c>SubmissionUrl</c> is <c>null</c> unless the
/// caller holds <c>sensitive_data.read</c>, <c>health.read</c> and <c>pay.read</c> (the link opens all three kinds of detail);
/// the link is then emailed to the candidate even when <c>sendEmail</c> was false. <c>ContractTemplate</c> is the template version
/// the candidate is locked to (empty for candidates from before versions were locked).
/// </summary>
public sealed record CandidateLinkResponse(
    CandidateSummary Candidate, string? SubmissionUrl, DateTimeOffset ExpiresAt, bool EmailSent, LockedTemplate? ContractTemplate);

/// <summary>Expected business failures of the candidate slices; the controller maps each to its HTTP status.</summary>
internal static class CandidateErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "candidate_not_found", "Candidate not found.");

    // AC-02.36: reported under "email" so the create form shows it next to the field.
    public static readonly Error DuplicateEmail = new(
        ErrorKind.Conflict, "candidate_duplicate_email", "A candidate or employee with this email already exists.", "email");

    // The email belongs to a person who is still employed: offboarding comes first, then a rehire is possible.
    public static readonly Error EmailEmployed = new(
        ErrorKind.Conflict, "candidate_email_employed", "This person is still employed. Complete their offboarding first.", "email");

    // Reported under "status" like EmployeeEmailTaken: the activation has no field of its own.
    public static readonly Error FormerEmployeeRehired = new(
        ErrorKind.Conflict, "former_employee_rehired", "This former employee has already been rehired.", "status");

    public static readonly Error AgreementDocumentLocked = new(
        ErrorKind.Conflict, "agreement_document_locked", "The agreement was generated for this candidate; its document cannot be replaced.");

    // AC-02.37: the activation has no email field of its own, so it is reported under "status".
    public static readonly Error EmployeeEmailTaken = new(
        ErrorKind.Conflict, "employee_email_taken", "An employee with this email already exists.");
}
