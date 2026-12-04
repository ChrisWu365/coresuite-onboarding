using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// One employee working at one site, from a start date until it is ended. A one-way flag rather than a status
/// machine: an assignment is active until <see cref="End"/>, never reopened (a new assignment is a new row).
/// </summary>
public sealed class EmployeeSite : AuditableEntity
{
    public const int RoleMaxLength = 100;

    public static readonly Error InactiveSite = new(ErrorKind.Conflict, "site_inactive", "The site is not active.");

    public static readonly Error AlreadyEnded = new(ErrorKind.Conflict, "assignment_ended", "The assignment has already ended.");

    public static readonly Error EndBeforeStart = new(
        ErrorKind.Validation, "end_before_start", "The end date cannot be before the start date.", "endDate");

    public static readonly Error RoleTooLong = new(
        ErrorKind.Validation, "role_too_long", "The role must be at most 100 characters.", "roleAtSite");

    // Used by EF Core when it materializes a row.
    private EmployeeSite()
    {
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid SiteId { get; private set; }

    /// <summary>Free text; empty when no role is on record.</summary>
    public string RoleAtSite { get; private set; } = string.Empty;

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public bool IsActive { get; private set; }

    public static EmployeeSite Create(Guid employeeId, Site site, string? roleAtSite, DateOnly startDate)
    {
        // Existing assignments stay when a site is deactivated; only new ones are refused.
        if (!site.IsActive)
        {
            throw new DomainException(InactiveSite);
        }

        var role = roleAtSite?.Trim() ?? string.Empty;
        if (role.Length > RoleMaxLength)
        {
            throw new DomainException(RoleTooLong);
        }

        return new EmployeeSite
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            SiteId = site.Id,
            RoleAtSite = role,
            StartDate = startDate,
            IsActive = true,
        };
    }

    /// <summary>Ends the assignment; <paramref name="endDate"/> is the last day worked and may equal the start date.</summary>
    public void End(DateOnly endDate)
    {
        if (!IsActive)
        {
            throw new DomainException(AlreadyEnded);
        }

        if (endDate < StartDate)
        {
            throw new DomainException(EndBeforeStart);
        }

        EndDate = endDate;
        IsActive = false;
    }
}
