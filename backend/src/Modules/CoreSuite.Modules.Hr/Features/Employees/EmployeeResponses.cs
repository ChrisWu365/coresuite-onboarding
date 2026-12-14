using CoreSuite.SharedKernel;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Documents;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees;

public sealed record EmployeeSummary(
    Guid Id,
    string FullName,
    string Email,
    string PositionTitle,
    LifecycleStatus LifecycleStatus,
    DateOnly? StartDate,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ActiveSiteResponse> ActiveSites)
{
    internal static EmployeeSummary From(Employee employee, IReadOnlyList<ActiveSiteResponse> activeSites) => new(
        employee.Id,
        employee.FullName,
        employee.Email,
        employee.PositionTitle,
        employee.LifecycleStatus,
        employee.StartDate,
        employee.CreatedAt,
        activeSites);
}

/// <summary>A site where the employee currently has an active assignment.</summary>
public sealed record ActiveSiteResponse(Guid SiteId, string SiteName);

public sealed record EmployeeHistoryEntry(
    string Action, string? FromStatus, string? ToStatus, string? Reason, string Actor, DateTimeOffset OccurredAt)
{
    internal static EmployeeHistoryEntry From(AuditLog log) =>
        new(log.Action, log.FromStatus, log.ToStatus, log.Reason, log.Actor, log.OccurredAt);
}

/// <summary>
/// A link to another employment record of the same person. <c>StartDate</c> and <c>EndDate</c> are the dates of that
/// record, <c>null</c> while not set.
/// </summary>
public sealed record EmployeeLink(Guid Id, string FullName, DateOnly? StartDate, DateOnly? EndDate);

/// <summary>
/// An employee detail. <c>RehireOf</c> is the earlier, ended employment this one continues (<c>null</c> for a first
/// employment); <c>RehiredAs</c> is the later employment that continues this ended one (<c>null</c> if the person
/// was not rehired).
/// </summary>
public sealed record EmployeeDetail(
    Guid Id,
    string FullName,
    string Email,
    string PositionTitle,
    LifecycleStatus LifecycleStatus,
    DateOnly? StartDate,
    DateTimeOffset CreatedAt,
    Guid CandidateId,
    DateOnly? DateOfBirth,
    string? Phone,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship,
    DateTimeOffset UpdatedAt,
    DateOnly? OffboardingDate,
    DateOnly? EndDate,
    string? OffboardingNotes,
    IReadOnlyList<DocumentResponse> Documents,
    IReadOnlyList<EmployeeHistoryEntry> History,
    IReadOnlyList<EmployeeSiteResponse> Assignments,
    EmployeePayrollResponse? Payroll,
    EmployeeLink? RehireOf,
    EmployeeLink? RehiredAs)
{
    internal static EmployeeDetail From(
        Employee employee,
        IReadOnlyList<DocumentResponse> documents,
        IEnumerable<AuditLog> history,
        IReadOnlyList<EmployeeSiteResponse> assignments,
        EmployeeLink? rehireOf,
        EmployeeLink? rehiredAs) => new(
        employee.Id,
        employee.FullName,
        employee.Email,
        employee.PositionTitle,
        employee.LifecycleStatus,
        employee.StartDate,
        employee.CreatedAt,
        employee.CandidateId,
        employee.DateOfBirth,
        employee.Phone,
        employee.Address,
        employee.EmergencyContactName,
        employee.EmergencyContactPhone,
        employee.EmergencyContactRelationship,
        employee.UpdatedAt,
        employee.OffboardingDate,
        employee.EndDate,
        employee.OffboardingNotes,
        documents,
        [.. history.Select(EmployeeHistoryEntry.From)],
        assignments,
        EmployeePayrollResponse.From(employee, DateTimeOffset.UtcNow),
        rehireOf,
        rehiredAs);
}

/// <summary>
/// The payroll and right-to-work details copied from the candidate when the worker was activated; read-only.
/// The whole object is <c>null</c> for an employee that has none of them. <c>VisaExpired</c> is true when the visa
/// expiry date is before today in New Zealand (the same rule as the candidate's <c>visaExpired</c>).
/// </summary>
public sealed record EmployeePayrollResponse(
    string? IrdNumber,
    string? TaxCode,
    KiwiSaverStatus? KiwiSaverStatus,
    decimal? KiwiSaverRate,
    string? BankAccount,
    WorkRightsStatus? WorkRightsStatus,
    DateOnly? VisaExpiryDate,
    bool VisaExpired)
{
    internal static EmployeePayrollResponse? From(Employee employee, DateTimeOffset now) =>
        employee.IrdNumber is null && employee.TaxCode is null && employee.KiwiSaverStatus is null && employee.BankAccount is null
            && employee.WorkRightsStatus is null
            ? null
            : new(
                employee.IrdNumber, employee.TaxCode, employee.KiwiSaverStatus, employee.KiwiSaverRate, employee.BankAccount,
                employee.WorkRightsStatus, employee.VisaExpiryDate,
                employee.VisaExpiryDate is { } expiry && expiry < WorkCalendar.Today(now));
}

/// <summary>Expected business failures of the employee slices; the controller maps each to its HTTP status.</summary>
internal static class EmployeeErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "employee_not_found", "Employee not found.");

    // AC-03.33: reported under "email" so the edit form shows it next to the field.
    public static readonly Error EmailTaken = new(
        ErrorKind.Conflict, "employee_email_taken", "Another employee or candidate with this email already exists.", "email");
}

internal static class EmployeeQueries
{
    /// <summary>
    /// The detail of an employee already loaded by the caller: its documents and its history, oldest entry first.
    /// Takes the entity rather than re-reading it, so a tracked employee keeps the values it holds.
    /// </summary>
    public static async Task<EmployeeDetail> BuildDetailAsync(this HrDbContext db, Employee employee, CancellationToken ct)
    {
        var history = await db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == AuditLog.EmployeeEntity && log.EntityId == employee.Id)
            .OrderBy(log => log.OccurredAt)
            .ThenBy(log => log.Id)
            .ToListAsync(ct);

        // Both links are indexed lookups (the primary key, and ux_employees_previous_employee_id) of one row each.
        var rehireOf = employee.PreviousEmployeeId is { } previousId
            ? await db.LinkAsync(row => row.Id == previousId, ct)
            : null;
        var rehiredAs = await db.LinkAsync(row => row.PreviousEmployeeId == employee.Id, ct);

        return EmployeeDetail.From(
            employee, await db.ListEmployeeDocumentsAsync(employee.Id, ct), history, await db.ListAssignmentsOfAsync(employee.Id, ct),
            rehireOf, rehiredAs);
    }

    private static Task<EmployeeLink?> LinkAsync(this HrDbContext db, Expression<Func<Employee, bool>> match, CancellationToken ct) =>
        db.Employees.AsNoTracking().Where(match)
            .Select(row => new EmployeeLink(row.Id, row.FullName, row.StartDate, row.EndDate))
            .SingleOrDefaultAsync(ct);
}
