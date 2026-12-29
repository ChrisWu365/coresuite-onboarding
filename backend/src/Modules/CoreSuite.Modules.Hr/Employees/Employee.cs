using System.Globalization;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// A person who has been hired. An employee is created by activating a candidate that is ready
/// (<see cref="Candidates.Candidate.Activate"/>), with at most one per candidate, or by the spreadsheet import, without a
/// candidate (Slice 54).
/// </summary>
public sealed partial class Employee : AuditableEntity
{
    public const int NameMaxLength = 200;
    public const int PositionTitleMaxLength = 200;
    public const int EmailMaxLength = 320;
    public const int PhoneMaxLength = 50;
    public const int AddressMaxLength = 500;
    public const int RelationshipMaxLength = 100;

    private const string IsoDate = "yyyy-MM-dd";

    private const string WorkRightsColumn = "work_rights_status";
    private const string VisaExpiryColumn = "visa_expiry_date";

    /// <summary>The state every new employee starts in, before the activation that follows at once.</summary>
    public const LifecycleStatus InitialLifecycleStatus = LifecycleStatus.OnboardingInProgress;

    /// <summary>
    /// The personal information that is encrypted at rest. The property is not mapped by EF Core: the column
    /// holds ciphertext bound to this row, which <see cref="FieldEncryptionInterceptor"/> writes on save and
    /// reads back through the setter below.
    /// </summary>
    internal static readonly IReadOnlyList<ProtectedField<Employee>> ProtectedFields =
    [
        new("email", Required: true, employee => employee.Email, (employee, value) => employee.Email = value ?? string.Empty,
            PersonEmails.Index),
        new("date_of_birth", Required: false,
            employee => employee.DateOfBirth?.ToString(IsoDate, CultureInfo.InvariantCulture),
            (employee, value) => employee.DateOfBirth = value is null ? null : DateOnly.ParseExact(value, IsoDate, CultureInfo.InvariantCulture)),
        new("phone", Required: false, employee => employee.Phone, (employee, value) => employee.Phone = value),
        new("address", Required: false, employee => employee.Address, (employee, value) => employee.Address = value),
        new("emergency_contact_name", Required: false,
            employee => employee.EmergencyContactName, (employee, value) => employee.EmergencyContactName = value),
        new("emergency_contact_phone", Required: false,
            employee => employee.EmergencyContactPhone, (employee, value) => employee.EmergencyContactPhone = value),
        new("emergency_contact_relationship", Required: false,
            employee => employee.EmergencyContactRelationship, (employee, value) => employee.EmergencyContactRelationship = value),
        // Free text the admin writes when offboarding starts; it may name health or family circumstances.
        new("offboarding_notes", Required: false, employee => employee.OffboardingNotes, (employee, value) => employee.OffboardingNotes = value),
        new("ird_number", Required: false, employee => employee.IrdNumber, (employee, value) => employee.IrdNumber = value),
        new("bank_account", Required: false, employee => employee.BankAccount, (employee, value) => employee.BankAccount = value),
        new("tax_code", Required: false, employee => employee.TaxCode, (employee, value) => employee.TaxCode = value),
        new("kiwisaver_status", Required: false, employee => employee.KiwiSaverStatus?.ToString(),
            (employee, value) => employee.KiwiSaverStatus = value is null ? null : Enum.Parse<KiwiSaverStatus>(value)),
        new("kiwisaver_rate", Required: false, employee => employee.KiwiSaverRate?.ToString(CultureInfo.InvariantCulture),
            (employee, value) => employee.KiwiSaverRate = value is null ? null : decimal.Parse(value, CultureInfo.InvariantCulture)),
        new(WorkRightsColumn, Required: false, employee => employee.WorkRightsStatus?.ToString(),
            (employee, value) => employee.WorkRightsStatus = value is null ? null : Enum.Parse<WorkRightsStatus>(value)),
        new(VisaExpiryColumn, Required: false, employee => employee.VisaExpiryDate?.ToString(IsoDate, CultureInfo.InvariantCulture),
            (employee, value) => employee.VisaExpiryDate = value is null ? null : DateOnly.ParseExact(value, IsoDate, CultureInfo.InvariantCulture)),
    ];

    // The two columns a query narrows by (only whether they are null: the values are encrypted).
    internal static string WorkRightsCiphertext => Ciphertext(WorkRightsColumn);

    internal static string VisaExpiryCiphertext => Ciphertext(VisaExpiryColumn);

    private static string Ciphertext(string column) => ProtectedFields.Single(field => field.Column == column).ShadowProperty;

    // Used by EF Core when it materializes a row.
    private Employee()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>PostgreSQL's <c>xmin</c>: changes with every write, so a save from a stale copy is refused.</summary>
    public uint Version { get; private set; }

    /// <summary>The candidate this employee was activated from; <c>null</c> for an imported employee, who never had one.</summary>
    public Guid? CandidateId { get; private set; }

    /// <summary>The ended employment this one continues (a rehire); <c>null</c> for a first employment.</summary>
    public Guid? PreviousEmployeeId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string PositionTitle { get; private set; } = string.Empty;

    /// <summary>Changes only through the state machine of <c>Employee.Lifecycle.cs</c>, never by assignment.</summary>
    public LifecycleStatus LifecycleStatus { get; private set; } = InitialLifecycleStatus;

    public DateOnly? DateOfBirth { get; private set; }

    public string? Phone { get; private set; }

    public string? Address { get; private set; }

    public string? EmergencyContactName { get; private set; }

    public string? EmergencyContactPhone { get; private set; }

    public string? EmergencyContactRelationship { get; private set; }

    /// <summary>The first day of employment; plain text in the database, it is not personal information.</summary>
    public DateOnly? StartDate { get; private set; }

    /// <summary>The date the admin entered when offboarding started; plain text in the database. Set by the state machine only.</summary>
    public DateOnly? OffboardingDate { get; private set; }

    /// <summary>
    /// The status a running offboarding started from, which cancelling returns to; <c>null</c> outside an offboarding and for
    /// offboardings completed before slice 46. Set by the state machine only.
    /// </summary>
    public LifecycleStatus? StatusBeforeOffboarding { get; private set; }

    /// <summary>The last day of employment, set when offboarding completes (the offboarding date). Set by the state machine only.</summary>
    public DateOnly? EndDate { get; private set; }

    /// <summary>Optional notes of the offboarding (at most 2000 characters); encrypted at rest, never written to the audit log.</summary>
    public string? OffboardingNotes { get; private set; }

    /// <summary>
    /// Records that this employment continues an ended one (a rehire). Called once, by the activation, before the first save.
    /// The earlier record is not changed: it learns of the link only by being pointed at.
    /// </summary>
    public void ContinueEmployment(Guid previousEmployeeId)
    {
        if (previousEmployeeId == Guid.Empty || previousEmployeeId == Id)
        {
            throw new ArgumentException("A rehire continues another employee record.", nameof(previousEmployeeId));
        }

        PreviousEmployeeId = previousEmployeeId;
    }

    /// <summary>
    /// Creates the employee of a candidate, starting its onboarding, with the profile and the payroll details it brings
    /// along (if any). The caller activates it (<see cref="Activate"/>) before it is saved.
    /// </summary>
    public static Employee Create(
        Guid candidateId, string fullName, string email, string positionTitle, EmployeeProfile? profile = null, EmployeePayroll? payroll = null)
    {
        if (candidateId == Guid.Empty)
        {
            throw new ArgumentException("An employee is created from a candidate.", nameof(candidateId));
        }

        var employee = new Employee { Id = Guid.CreateVersion7(), CandidateId = candidateId };
        employee.UpdateProfile(fullName, email, positionTitle, profile ?? new EmployeeProfile(null, null, null, null, null, null, null));
        employee.ApplyPayroll(payroll);
        return employee;
    }

    public static readonly Error ImportNotStarted = new(
        ErrorKind.Validation, "import_not_started", "This person has not started yet: invite them as a candidate.", "startDate");

    /// <summary>The reason on the history entry of an import: it is the recorded override of the activation rules.</summary>
    public const string ImportOverrideReason = "Already working here; no agreement or H&S acknowledgement on record";

    /// <summary>
    /// Creates the employee of a person who already works for the company (the spreadsheet import), without a candidate and
    /// already <c>Active</c>. Only someone who has started can be imported: a new hire goes through the candidate onboarding.
    /// </summary>
    public static Employee Import(string fullName, string email, string positionTitle, EmployeeProfile profile, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.StartDate is not { } start || start > today)
        {
            throw new DomainException(ImportNotStarted);
        }

        var employee = new Employee { Id = Guid.CreateVersion7() };
        employee.UpdateProfile(fullName, email, positionTitle, profile);
        employee.Machine.Fire(EmployeeTrigger.Import);
        return employee;
    }

    /// <summary>
    /// Replaces the name, email, position and the whole profile. Every value is checked before the first one is
    /// assigned, so a refused update changes nothing.
    /// </summary>
    public void UpdateProfile(string fullName, string email, string positionTitle, EmployeeProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var name = Required(fullName, NameMaxLength, nameof(fullName));
        var mail = Required(email, EmailMaxLength, nameof(email));
        var title = Required(positionTitle, PositionTitleMaxLength, nameof(positionTitle));
        var phone = Optional(profile.Phone, PhoneMaxLength, "Phone");
        var address = Optional(profile.Address, AddressMaxLength, "Address");
        var contactName = Optional(profile.EmergencyContactName, NameMaxLength, "Emergency contact name");
        var contactPhone = Optional(profile.EmergencyContactPhone, PhoneMaxLength, "Emergency contact phone");
        var relationship = Optional(profile.EmergencyContactRelationship, RelationshipMaxLength, "Emergency contact relationship");

        FullName = name;
        Email = mail;
        PositionTitle = title;
        DateOfBirth = profile.DateOfBirth;
        Phone = phone;
        Address = address;
        EmergencyContactName = contactName;
        EmergencyContactPhone = contactPhone;
        EmergencyContactRelationship = relationship;
        StartDate = profile.StartDate;
    }

    // A blank optional value is stored as "none" rather than as an empty string.
    private static string? Optional(string? value, int maxLength, string label)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= maxLength
            ? trimmed
            : throw new DomainException(
                new Error(ErrorKind.Validation, "profile_invalid", $"{label} must be at most {maxLength} characters.", "profile"));
    }

    private static string Required(string value, int maxLength, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength
            ? trimmed
            : throw new ArgumentException($"The value has at most {maxLength} characters.", paramName);
    }
}
