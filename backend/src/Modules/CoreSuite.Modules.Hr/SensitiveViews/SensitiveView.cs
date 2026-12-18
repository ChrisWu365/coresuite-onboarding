using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.SensitiveViews;

/// <summary>
/// One time a member was sent the full value of sensitive details, or a personal file or link (slice 41). It names who, whose
/// record, which groups, which card and when, and never a value. Append-only: the only way in is <see cref="Create"/>, nothing
/// changes or deletes a row, and the application's database role is not allowed to (<c>DatabaseRoleSetup</c>).
/// </summary>
public sealed class SensitiveView
{
    public const int ItemMaxLength = 100;

    public const int ViewerEmailMaxLength = 320;

    // Used by EF Core when it materializes a row.
    private SensitiveView()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The member's account id.</summary>
    public Guid ViewerId { get; private set; }

    /// <summary>The member's email at the time: the account may change it later.</summary>
    public string ViewerEmail { get; private set; } = string.Empty;

    /// <summary>The candidate whose details were shown; exactly one of this and <see cref="EmployeeId"/> is set.</summary>
    public Guid? CandidateId { get; private set; }

    public Guid? EmployeeId { get; private set; }

    public bool Personal { get; private set; }

    public bool Health { get; private set; }

    public bool Pay { get; private set; }

    /// <summary>The card ("Tax and bank details"), the kind of file or "Personal link". Never a value or a file name.</summary>
    public string Item { get; private set; } = string.Empty;

    /// <summary><c>null</c> for a plain "Show".</summary>
    public SensitiveViewPurpose? Purpose { get; private set; }

    /// <summary>UTC.</summary>
    public DateTimeOffset ViewedAt { get; private set; }

    public static SensitiveView Create(
        Guid viewerId, string viewerEmail, Guid? candidateId, Guid? employeeId, bool personal, bool health, bool pay, string item,
        SensitiveViewPurpose? purpose, DateTimeOffset viewedAt)
    {
        if ((candidateId is null) == (employeeId is null))
        {
            throw new DomainException("A view belongs to exactly one candidate or employee.");
        }

        if (!personal && !health && !pay)
        {
            throw new DomainException("A view names at least one group of details.");
        }

        return new SensitiveView
        {
            Id = Guid.CreateVersion7(),
            ViewerId = viewerId,
            ViewerEmail = viewerEmail,
            CandidateId = candidateId,
            EmployeeId = employeeId,
            Personal = personal,
            Health = health,
            Pay = pay,
            Item = item,
            Purpose = purpose,
            ViewedAt = viewedAt.ToUniversalTime(),
        };
    }
}
