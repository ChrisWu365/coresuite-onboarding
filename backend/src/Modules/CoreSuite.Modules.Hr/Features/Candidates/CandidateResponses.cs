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
    internal static CandidateHistoryEntry From(AuditLog log) =>
        new(log.Action, log.FromStatus, log.ToStatus, log.Reason, log.Actor, log.OccurredAt);
}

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
    OnboardingDetails Onboarding,
    DateOnly? StartDate,
    bool RequireReviewBeforeContract,
    LockedTemplate? ContractTemplate,
    IReadOnlyList<LockedHsVersion> HsDocuments,
    CandidateAgreement? Agreement,
    CandidateSignatureResponse? Signature,
    CandidateInduction? Induction,
    PreviousEmploymentInfo? PreviousEmployment)
{
    internal static CandidateDetail From(
        Candidate candidate, IEnumerable<AuditLog> history, IReadOnlyList<DocumentResponse> documents, CandidateAgreementInfo agreement,
        PreviousEmploymentInfo? previousEmployment) => new(
        candidate.Id,
        candidate.FullName,
        candidate.Email,
        candidate.PositionTitle,
        candidate.Status,
        candidate.TokenExpiresAt,
        candidate.SubmittedAt,
        candidate.CreatedAt,
        candidate.DateOfBirth,
        candidate.Phone,
        candidate.Address,
        candidate.EmergencyContactName,
        candidate.EmergencyContactPhone,
        candidate.EmergencyContactRelationship,
        candidate.ReviewNote,
        candidate.ConvertedEmployeeId,
        candidate.UpdatedAt,
        [.. history.Select(CandidateHistoryEntry.From)],
        documents,
        candidate.PayRate,
        OnboardingDetails.From(candidate, DateTimeOffset.UtcNow),
        candidate.StartDate,
        candidate.RequireReviewBeforeContract,
        agreement.Template,
        agreement.HsDocuments,
        agreement.Agreement,
        agreement.Signature,
        agreement.Induction,
        previousEmployment);
}

/// <summary>
/// The candidate's most recent ended employment, found by email address. <c>EndDate</c> is the date that employment
/// ended, <c>null</c> while not set.
/// </summary>
public sealed record PreviousEmploymentInfo(Guid Id, string FullName, DateOnly? EndDate);

/// <summary>
/// The only response that carries the submission link. The token in <c>SubmissionUrl</c> is not stored,
/// so it cannot be shown again; a lost link is replaced by regenerating it. <c>ContractTemplate</c> is the template version
/// the candidate is locked to (empty for candidates from before versions were locked).
/// </summary>
public sealed record CandidateLinkResponse(
    CandidateSummary Candidate, string SubmissionUrl, DateTimeOffset ExpiresAt, bool EmailSent, LockedTemplate? ContractTemplate);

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
