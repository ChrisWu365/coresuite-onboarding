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
    public const string AssignmentNotFound = "Assignment not found.";

    public const string UnknownSite = "The site does not exist.";

    public const string AlreadyAssigned = "The employee already has an active assignment at this site.";
}
