using System.Globalization;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// A person invited to submit their details before being hired. <see cref="Status"/> changes only through the
/// methods below, each of which fires the state machine; an illegal move throws <see cref="DomainException"/>.
/// </summary>
public sealed partial class Candidate : AuditableEntity
{
    public const int NameMaxLength = 200;
    public const int PositionTitleMaxLength = 200;
    public const int EmailMaxLength = 320;
    public const int PhoneMaxLength = 50;
    public const int AddressMaxLength = 500;
    public const int RelationshipMaxLength = 100;
    public const int ReviewNoteMaxLength = 1000;

    /// <summary>Why a second conversion is refused, by the entity or, behind it, by the unique index on the employee.</summary>
    public static readonly Error AlreadyConverted = new(
        ErrorKind.Conflict, "already_converted", "The candidate has already been converted to an employee.");

    public static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(7);

    /// <summary>
    /// The personal information that is encrypted at rest. These properties are not mapped by EF Core: the
    /// columns hold ciphertext bound to this row, which <see cref="FieldEncryptionInterceptor"/> writes on save
    /// and reads back through the setters below.
    /// </summary>
    internal static readonly IReadOnlyList<ProtectedField<Candidate>> ProtectedFields =
    [
        new("email", Required: true, candidate => candidate.Email, (candidate, value) => candidate.Email = value ?? string.Empty,
            PersonEmails.Index),
        new("date_of_birth", Required: false,
            candidate => candidate.DateOfBirth?.ToString(IsoDate, CultureInfo.InvariantCulture),
            (candidate, value) => candidate.DateOfBirth = value is null ? null : DateOnly.ParseExact(value, IsoDate, CultureInfo.InvariantCulture)),
        new("phone", Required: false, candidate => candidate.Phone, (candidate, value) => candidate.Phone = value),
        new("address", Required: false, candidate => candidate.Address, (candidate, value) => candidate.Address = value),
        new("emergency_contact_name", Required: false,
            candidate => candidate.EmergencyContactName, (candidate, value) => candidate.EmergencyContactName = value),
        new("emergency_contact_phone", Required: false,
            candidate => candidate.EmergencyContactPhone, (candidate, value) => candidate.EmergencyContactPhone = value),
        new("emergency_contact_relationship", Required: false,
            candidate => candidate.EmergencyContactRelationship, (candidate, value) => candidate.EmergencyContactRelationship = value),
    ];

    private const string IsoDate = "yyyy-MM-dd";

    private StateMachine<CandidateStatus, CandidateTrigger>? _machine;

    // Used by EF Core when it materializes a row.
    private Candidate()
    {
    }

    public Guid Id { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string PositionTitle { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public CandidateStatus Status { get; private set; } = CandidateStatus.Draft;

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset TokenExpiresAt { get; private set; }

    public DateOnly? DateOfBirth { get; private set; }

    public string? Phone { get; private set; }

    public string? Address { get; private set; }

    public string? EmergencyContactName { get; private set; }

    public string? EmergencyContactPhone { get; private set; }

    public string? EmergencyContactRelationship { get; private set; }

    /// <summary>Why the reviewer asked for changes or rejected; cleared when the candidate submits again.</summary>
    public string? ReviewNote { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    /// <summary>The employee this candidate became; set once, by <see cref="ConvertToEmployee"/>.</summary>
    public Guid? ConvertedEmployeeId { get; private set; }

    /// <summary>True in the statuses where the candidate may still change the form and its documents.</summary>
    public bool IsEditableByCandidate => Machine.CanFire(CandidateTrigger.Submit);

    private StateMachine<CandidateStatus, CandidateTrigger> Machine => _machine ??= BuildMachine();

    public bool IsTokenExpired(DateTimeOffset now) => now >= TokenExpiresAt;

    /// <summary>Creates a draft candidate and the secret token of its first submission link.</summary>
    public static (Candidate Candidate, string Token) Create(string fullName, string email, string positionTitle, DateTimeOffset now)
    {
        var candidate = new Candidate
        {
            Id = Guid.CreateVersion7(),
            FullName = Required(fullName, NameMaxLength, nameof(fullName)),
            Email = Required(email, EmailMaxLength, nameof(email)),
            PositionTitle = Required(positionTitle, PositionTitleMaxLength, nameof(positionTitle)),
        };

        return (candidate, candidate.IssueToken(now));
    }

    /// <summary>Replaces the submission link. The previous token stops working because its hash is overwritten.</summary>
    public string RegenerateToken(DateTimeOffset now)
    {
        // The candidate may only edit in Draft / ChangesRequested, so a link is pointless in any other status.
        Machine.Fire(CandidateTrigger.RegenerateLink);
        return IssueToken(now);
    }

    public void Submit(CandidateSubmission submission, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(submission);
        EnsureCanFire(CandidateTrigger.Submit);
        if (IsTokenExpired(now))
        {
            throw new DomainException("The submission link has expired.");
        }

        if (submission.DateOfBirth is not { } dateOfBirth)
        {
            throw new DomainException("Date of birth is required.");
        }

        // Every value is checked before the first assignment, so a refused submission changes nothing.
        var phone = Provided(submission.Phone, PhoneMaxLength, "Phone");
        var address = Provided(submission.Address, AddressMaxLength, "Address");
        var contactName = Provided(submission.EmergencyContactName, NameMaxLength, "Emergency contact name");
        var contactPhone = Provided(submission.EmergencyContactPhone, PhoneMaxLength, "Emergency contact phone");
        var relationship = Provided(submission.EmergencyContactRelationship, RelationshipMaxLength, "Emergency contact relationship");

        Machine.Fire(CandidateTrigger.Submit);
        DateOfBirth = dateOfBirth;
        Phone = phone;
        Address = address;
        EmergencyContactName = contactName;
        EmergencyContactPhone = contactPhone;
        EmergencyContactRelationship = relationship;
        ReviewNote = null;
        SubmittedAt = now.ToUniversalTime();
    }

    public void StartReview() => Machine.Fire(CandidateTrigger.StartReview);

    public void Approve() => Machine.Fire(CandidateTrigger.Approve);

    /// <summary>
    /// Sends the candidate back to edit. The link expiry restarts from now: the review may have used up the days left
    /// on it, and the candidate would find an expired link while the admin is the one who asked for the changes.
    /// </summary>
    public void RequestChanges(string reason, DateTimeOffset now)
    {
        FireWithReason(CandidateTrigger.RequestChanges, reason);
        TokenExpiresAt = now.ToUniversalTime() + TokenLifetime;
    }

    public void Reject(string reason) => FireWithReason(CandidateTrigger.Reject, reason);

    private void FireWithReason(CandidateTrigger trigger, string reason)
    {
        EnsureCanFire(trigger);
        var note = Provided(reason, ReviewNoteMaxLength, "Reason");
        Machine.Fire(trigger);
        ReviewNote = note;
    }

    private string IssueToken(DateTimeOffset now)
    {
        var token = CandidateToken.Generate();
        TokenHash = CandidateToken.Hash(token);
        TokenExpiresAt = now.ToUniversalTime() + TokenLifetime;
        return token;
    }

    private void EnsureCanFire(CandidateTrigger trigger)
    {
        if (!Machine.CanFire(trigger))
        {
            throw InvalidTransition(Status, trigger);
        }
    }

    private StateMachine<CandidateStatus, CandidateTrigger> BuildMachine()
    {
        var machine = new StateMachine<CandidateStatus, CandidateTrigger>(() => Status, status => Status = status);
        machine.OnUnhandledTrigger((status, trigger) => throw InvalidTransition(status, trigger));

        machine.Configure(CandidateStatus.Draft)
            .Permit(CandidateTrigger.Submit, CandidateStatus.Submitted)
            .InternalTransition(CandidateTrigger.RegenerateLink, () => { });
        machine.Configure(CandidateStatus.Submitted)
            .Permit(CandidateTrigger.StartReview, CandidateStatus.PendingReview);
        machine.Configure(CandidateStatus.PendingReview)
            .Permit(CandidateTrigger.Approve, CandidateStatus.Approved)
            .Permit(CandidateTrigger.Reject, CandidateStatus.Rejected)
            .Permit(CandidateTrigger.RequestChanges, CandidateStatus.ChangesRequested);
        machine.Configure(CandidateStatus.ChangesRequested)
            .Permit(CandidateTrigger.Submit, CandidateStatus.Submitted)
            .InternalTransition(CandidateTrigger.RegenerateLink, () => { });
        // Approved and Rejected are final: no trigger leaves them.

        return machine;
    }

    private static DomainException InvalidTransition(CandidateStatus status, CandidateTrigger trigger) =>
        new($"'{trigger}' is not allowed while the candidate is {status}.");

    private static string Required(string value, int maxLength, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength
            ? trimmed
            : throw new ArgumentException($"The value has at most {maxLength} characters.", paramName);
    }

    private static string Provided(string? value, int maxLength, string label)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException($"{label} is required.");
        }

        return trimmed.Length <= maxLength
            ? trimmed
            : throw new DomainException($"{label} must be at most {maxLength} characters.");
    }
}
