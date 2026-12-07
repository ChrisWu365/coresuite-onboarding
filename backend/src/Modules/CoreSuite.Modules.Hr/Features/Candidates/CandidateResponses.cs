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
    OnboardingDetails Onboarding)
{
    internal static CandidateDetail From(Candidate candidate, IEnumerable<AuditLog> history, IReadOnlyList<DocumentResponse> documents) => new(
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
        OnboardingDetails.From(candidate, DateTimeOffset.UtcNow));
}

/// <summary>
/// The only response that carries the submission link. The token in <c>SubmissionUrl</c> is not stored,
/// so it cannot be shown again; a lost link is replaced by regenerating it.
/// </summary>
public sealed record CandidateLinkResponse(CandidateSummary Candidate, string SubmissionUrl, DateTimeOffset ExpiresAt, bool EmailSent);

/// <summary>Expected business failures of the candidate slices; the controller maps each to its HTTP status.</summary>
internal static class CandidateErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "candidate_not_found", "Candidate not found.");

    // AC-02.36: reported under "email" so the create form shows it next to the field.
    public static readonly Error DuplicateEmail = new(
        ErrorKind.Conflict, "candidate_duplicate_email", "A candidate or employee with this email already exists.", "email");

    // AC-02.37: the conversion has no email field of its own, so it is reported under "status".
    public static readonly Error EmployeeEmailTaken = new(
        ErrorKind.Conflict, "employee_email_taken", "An employee with this email already exists.");
}
