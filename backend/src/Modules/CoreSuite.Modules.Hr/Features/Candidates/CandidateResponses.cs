using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Documents;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>Whose move it is on a candidate. Decided by the server.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CandidateStage>))]
public enum CandidateStage
{
    /// <summary>HR has something to do: review, activate, or send a new link for an expired one.</summary>
    NeedsYou,

    /// <summary>In progress, and the next step is the candidate's.</summary>
    WaitingOnCandidate,

    /// <summary><c>Active</c> or <c>Closed</c>.</summary>
    Finished,
}

/// <param name="Id">The candidate.</param>
/// <param name="FullName">Full name.</param>
/// <param name="Email">Email address.</param>
/// <param name="PositionTitle">Position offered.</param>
/// <param name="Status">Onboarding status.</param>
/// <param name="TokenExpiresAt">When the current link expires (UTC).</param>
/// <param name="SubmittedAt">When the details were submitted.</param>
/// <param name="CreatedAt">When the candidate was created.</param>
/// <param name="Stage">Whose move it is.</param>
/// <param name="LinkExpired">The link has expired while the candidate still needs it.</param>
public sealed record CandidateSummary(
    Guid Id,
    string FullName,
    string Email,
    string PositionTitle,
    CandidateStatus Status,
    DateTimeOffset TokenExpiresAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset CreatedAt,
    CandidateStage Stage,
    bool LinkExpired)
{
    internal static CandidateSummary From(Candidate candidate, CandidateStage stage, bool linkExpired) => new(
        candidate.Id,
        candidate.FullName,
        candidate.Email,
        candidate.PositionTitle,
        candidate.Status,
        candidate.TokenExpiresAt,
        candidate.SubmittedAt,
        candidate.CreatedAt,
        stage,
        linkExpired);
}

public sealed record CandidateHistoryEntry(
    string Action, string? FromStatus, string? ToStatus, string? Reason, string Actor, DateTimeOffset OccurredAt)
{
    // The reason of an approval is the one text that can state a pay rate (ApproveHandler); the amounts stay in the stored history and are
    // shown to nobody (AC-41.3). A closing after signing is told from the candidate (ClosingHistory). The other reasons are typed by HR.
    internal static CandidateHistoryEntry From(AuditLog log, Candidate candidate) => new(
        log.Action, log.FromStatus, log.ToStatus, ReasonOf(log, candidate), log.Actor, log.OccurredAt);

    private static string? ReasonOf(AuditLog log, Candidate candidate) => log.Action switch
    {
        CandidateAuditActions.Approved when log.Reason is not null => PayRateChangeText.WithoutAmounts,
        CandidateAuditActions.Closed when candidate.ClosingOutcome is not null => ClosingHistory.Shown(candidate),
        _ => log.Reason,
    };
}

/// <summary>
/// A candidate detail. It holds no full value of the groups <c>Personal</c>, <c>Health</c> or <c>Pay</c> (slice 41): only
/// partly hidden text (<c>dateOfBirthMasked</c>, <c>addressMasked</c>), flags and counts. The full values come from the show
/// endpoints (<c>personal-details</c>, <c>health-details</c>, <c>pay-rate</c>), each of which writes a log entry.
/// <c>Withheld</c> lists every group of details the caller's role may not read (empty for full access); what belongs to those
/// groups is <c>null</c>: <c>Personal</c> (no <c>sensitive_data.read</c>) the masked date of birth, address, visa, IRD, tax,
/// KiwiSaver and bank details and the signer IP addresses, <c>Health</c> (no <c>health.read</c>) the health summary,
/// <c>Pay</c> (no <c>pay.read</c>) <c>payRateSet</c>. The amounts in the history reason of an approval read "Pay rate changed.".
/// <c>HasEnteredDetails</c> is true once the candidate has saved details or uploaded a document: changing the email always
/// needs <c>pay.read</c>, and for such a candidate <c>sensitive_data.read</c> and <c>health.read</c> as well.
/// Names, work rights status, phone, emergency contacts, file names and notes typed by HR are always shown.
/// <c>Closing</c> is what happened to a candidate closed after signing (its note is <c>reviewNote</c>); <c>null</c> otherwise,
/// also for a candidate closed before signing.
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
    string? DateOfBirthMasked,
    string? Phone,
    string? AddressMasked,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship,
    string? ReviewNote,
    Guid? ConvertedEmployeeId,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<CandidateHistoryEntry> History,
    IReadOnlyList<DocumentResponse> Documents,
    bool? PayRateSet,
    CandidateOnboardingDetail Onboarding,
    DateOnly? StartDate,
    bool RequireReviewBeforeContract,
    LockedTemplate? ContractTemplate,
    IReadOnlyList<LockedHsVersion> HsDocuments,
    CandidateAgreement? Agreement,
    CandidateSignatureResponse? Signature,
    CandidateInduction? Induction,
    PreviousEmploymentInfo? PreviousEmployment,
    IReadOnlyList<WithheldGroup> Withheld,
    bool HasEnteredDetails,
    CandidateClosing? Closing)
{
    internal static CandidateDetail From(
        Candidate candidate, IEnumerable<AuditLog> history, IReadOnlyList<DocumentResponse> documents, CandidateAgreementInfo agreement,
        PreviousEmploymentInfo? previousEmployment, bool hasEnteredDetails, DetailAccess access) => new(
        candidate.Id,
        candidate.FullName,
        candidate.Email,
        candidate.PositionTitle,
        candidate.Status,
        candidate.TokenExpiresAt,
        candidate.SubmittedAt,
        candidate.CreatedAt,
        access.Personal && candidate.DateOfBirth is { } birth ? SensitiveMask.Date(birth) : null,
        candidate.Phone,
        access.Personal && candidate.Address is { } address ? SensitiveMask.Address(address) : null,
        candidate.EmergencyContactName,
        candidate.EmergencyContactPhone,
        candidate.EmergencyContactRelationship,
        candidate.ReviewNote,
        candidate.ConvertedEmployeeId,
        candidate.UpdatedAt,
        [.. history.Select(log => CandidateHistoryEntry.From(log, candidate))],
        documents,
        access.Pay ? candidate.PayRate is not null : null,
        CandidateOnboardingDetail.From(
            OnboardingDetails.From(candidate, DateTimeOffset.UtcNow), access, candidate.Status == CandidateStatus.Active),
        candidate.StartDate,
        candidate.RequireReviewBeforeContract,
        agreement.Template,
        agreement.HsDocuments,
        agreement.Agreement,
        agreement.Signature is { } signature && !access.Personal ? signature with { IpAddressMasked = null } : agreement.Signature,
        agreement.Induction is { } induction && !access.Personal ? induction with { IpAddressMasked = null } : agreement.Induction,
        previousEmployment,
        access.Withheld(),
        hasEnteredDetails,
        CandidateClosing.From(candidate));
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
/// the link is then emailed to the candidate even when <c>sendEmail</c> was false. <c>Email</c> says what happened to that email and <c>EmailProblem</c> why it failed. <c>ContractTemplate</c> is the template version
/// the candidate is locked to (empty for candidates from before versions were locked).
/// </summary>
public sealed record CandidateLinkResponse(
    CandidateSummary Candidate, string? SubmissionUrl, DateTimeOffset ExpiresAt, LinkEmailResult Email, LockedTemplate? ContractTemplate, string? EmailProblem);

/// <summary>The outcome of one link email, with the sentence to show when it failed.</summary>
public sealed record LinkEmail(LinkEmailResult Result, string? Problem);

/// <summary>What happened to the email that carries a candidate's link. A failed email never undoes the saved change.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<LinkEmailResult>))]
public enum LinkEmailResult
{
    /// <summary>The email went out.</summary>
    Sent,

    /// <summary>The caller chose not to send one.</summary>
    NotRequested,

    /// <summary>Sending failed; the link must be passed on another way.</summary>
    Failed,
}

/// <summary>A newly issued candidate link, shown once. The previous link no longer works.</summary>
/// <param name="SubmissionUrl">The link; <c>null</c> unless the caller holds <c>sensitive_data.read</c>, <c>health.read</c> and <c>pay.read</c>.</param>
/// <param name="ExpiresAt">When the link expires (UTC).</param>
/// <param name="Email">What happened to the email with the link.</param>
/// <param name="EmailProblem">Why the email was not sent and what to do about it; <c>null</c> unless <c>Email</c> is <c>Failed</c>.</param>
public sealed record IssuedCandidateLink(string? SubmissionUrl, DateTimeOffset ExpiresAt, LinkEmailResult Email, string? EmailProblem);

/// <summary>The answer to a correction of the invitation.</summary>
/// <param name="Candidate">The candidate after the correction.</param>
/// <param name="Link">The new link when the email address changed; otherwise <c>null</c>: the old link stays and nothing is sent.</param>
public sealed record CorrectInvitationResponse(CandidateDetail Candidate, IssuedCandidateLink? Link);

/// <summary>The answer to a request for changes.</summary>
/// <param name="Candidate">The candidate, <c>Invited</c> again.</param>
/// <param name="Link">The new link; the old one no longer works.</param>
public sealed record RequestChangesResponse(CandidateDetail Candidate, IssuedCandidateLink Link);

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

    public static readonly Error SignedDocumentLocked = new(
        ErrorKind.Conflict, "signed_document_locked", "The signed agreement cannot be replaced.");

    // AC-02.37: the activation has no email field of its own, so it is reported under "status".
    public static readonly Error EmployeeEmailTaken = new(
        ErrorKind.Conflict, "employee_email_taken", "An employee with this email already exists.");
}

/// <summary>Who HR can activate next, and how many are waiting.</summary>
/// <param name="CandidateId">The one among <c>ready</c> who has waited longest; <c>null</c> when <c>ready</c> is 0.</param>
/// <param name="FullName">That candidate's name; <c>null</c> when <c>ready</c> is 0.</param>
/// <param name="Ready">Candidates who can be activated now.</param>
/// <param name="VisaExpired">Candidates ready for activation but left out of <c>ready</c> because their work visa has expired.</param>
public sealed record NextToActivateResponse(Guid? CandidateId, string? FullName, int Ready, int VisaExpired);
