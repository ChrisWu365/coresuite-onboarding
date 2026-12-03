using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// A person who has been hired. An employee is created only by converting an approved candidate
/// (<see cref="Candidates.Candidate.ConvertToEmployee"/>) and there is at most one per candidate.
/// </summary>
public sealed class Employee : AuditableEntity
{
    public const int NameMaxLength = 200;
    public const int PositionTitleMaxLength = 200;
    public const int EmailMaxLength = 320;

    /// <summary>
    /// The personal information that is encrypted at rest. The property is not mapped by EF Core: the column
    /// holds ciphertext bound to this row, which <see cref="FieldEncryptionInterceptor"/> writes on save and
    /// reads back through the setter below.
    /// </summary>
    internal static readonly IReadOnlyList<ProtectedField<Employee>> ProtectedFields =
    [
        new("email", Required: true, employee => employee.Email, (employee, value) => employee.Email = value ?? string.Empty),
    ];

    // Used by EF Core when it materializes a row.
    private Employee()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The candidate this employee was converted from.</summary>
    public Guid CandidateId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string PositionTitle { get; private set; } = string.Empty;

    /// <summary>Never changes yet: the first transition brings the state machine that will govern it.</summary>
    public LifecycleStatus LifecycleStatus { get; private set; } = LifecycleStatus.OnboardingInProgress;

    /// <summary>Creates the employee of a candidate, starting its onboarding.</summary>
    public static Employee Create(Guid candidateId, string fullName, string email, string positionTitle)
    {
        if (candidateId == Guid.Empty)
        {
            throw new ArgumentException("An employee is created from a candidate.", nameof(candidateId));
        }

        return new Employee
        {
            Id = Guid.CreateVersion7(),
            CandidateId = candidateId,
            FullName = Required(fullName, NameMaxLength, nameof(fullName)),
            Email = Required(email, EmailMaxLength, nameof(email)),
            PositionTitle = Required(positionTitle, PositionTitleMaxLength, nameof(positionTitle)),
        };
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
