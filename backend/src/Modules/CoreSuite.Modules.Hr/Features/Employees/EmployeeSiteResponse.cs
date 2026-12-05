using CoreSuite.SharedKernel;
using CoreSuite.Modules.Hr.Employees;

namespace CoreSuite.Modules.Hr.Features.Employees;

public sealed record EmployeeSiteResponse(
    Guid Id,
    Guid EmployeeId,
    Guid SiteId,
    string SiteName,
    string RoleAtSite,
    DateOnly StartDate,
    DateOnly? EndDate,
    bool IsActive)
{
    internal static EmployeeSiteResponse From(EmployeeSite row, string siteName) =>
        new(row.Id, row.EmployeeId, row.SiteId, siteName, row.RoleAtSite, row.StartDate, row.EndDate, row.IsActive);
}

/// <summary>Expected business failures of the assignment slices; the controller maps each to its HTTP status.</summary>
internal static class EmployeeSiteErrors
{
    public static readonly Error AssignmentNotFound = new(ErrorKind.NotFound, "assignment_not_found", "Assignment not found.");

    // AC-03.30: a site id that matches no site is a missing thing, not a conflicting state.
    public static readonly Error UnknownSite = new(ErrorKind.NotFound, "site_not_found", "The site does not exist.");

    // AC-03.31: an assignment cannot start before the employee did.
    public static readonly Error StartBeforeEmployeeStart = new(
        ErrorKind.Validation, "start_before_employee_start", "The start date cannot be before the employee's start date.", "startDate");

    // AC-03.32: an end date is a fact that has happened, so it cannot lie in the future.
    public static readonly Error EndInFuture = new(
        ErrorKind.Validation, "end_in_future", "The end date cannot be in the future.", "endDate");

    // AC-06.10: an offboarded employee is not given new work.
    public static readonly Error EmployeeInactive = new(ErrorKind.Conflict, "employee_inactive", "The employee is inactive.");

    public static readonly Error AlreadyAssigned = new(ErrorKind.Conflict, "already_assigned", "The employee already has an active assignment at this site.");
}
