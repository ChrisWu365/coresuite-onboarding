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
/// An employee detail. It holds no full value of the group <c>Personal</c> (slice 41): only partly hidden text
/// (<c>dateOfBirthMasked</c>, <c>addressMasked</c> and the masked fields of <c>payroll</c>) and flags. The full values come from
/// <c>POST api/admin/employees/{id}/personal-details</c>, which writes a log entry.
/// <c>Withheld</c> lists every group of details the caller's role may not read (empty for full access);
/// what belongs to those groups is <c>null</c>: <c>Personal</c> (no <c>sensitive_data.read</c>) the masked date of birth and
/// address and the IRD number, tax code, KiwiSaver, bank account, visa expiry, <c>visaExpired</c> and
/// <c>visaExpiresSoon</c> of <c>payroll</c>. Names, work rights status, phone, emergency contacts, file names and notes typed by HR are always shown. <c>RehireOf</c> is the earlier, ended employment this one continues (<c>null</c> for a first
/// employment); <c>RehiredAs</c> is the later employment that continues this ended one (<c>null</c> if the person
/// was not rehired). <c>Version</c> changes with every write to the employee; <c>PUT api/admin/employees/{id}/right-to-work</c>
/// sends it back, so that a change made from a stale page is refused. For a member limited to sites <c>assignments</c> holds only
/// those at their sites, <c>withheld</c> says what is left out (<c>Records</c>, <c>Contact</c>), and <c>contactFrom</c> is the day
/// from which a withheld phone and emergency contact are shown; it is <c>null</c> unless <c>Contact</c> is listed.
/// </summary>
public sealed record EmployeeDetail(
    Guid Id,
    string FullName,
    string Email,
    string PositionTitle,
    LifecycleStatus LifecycleStatus,
    DateOnly? StartDate,
    DateTimeOffset CreatedAt,
    Guid? CandidateId,
    string? DateOfBirthMasked,
    string? Phone,
    string? AddressMasked,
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
    EmployeeLink? RehiredAs,
    IReadOnlyList<WithheldGroup> Withheld,
    uint Version,
    DateOnly? ContactFrom)
{
    internal static EmployeeDetail From(
        Employee employee,
        IReadOnlyList<DocumentResponse> documents,
        IEnumerable<AuditLog> history,
        IReadOnlyList<EmployeeSiteResponse> assignments,
        EmployeeLink? rehireOf,
        EmployeeLink? rehiredAs,
        DetailAccess access)
    {
        // Before the first day at one of the member's sites the phone and the emergency contact are not needed (AC-55.27).
        var contactFrom = access.SiteLimited ? FirstDayAhead(assignments, WorkCalendar.Today(DateTimeOffset.UtcNow)) : null;
        var contact = contactFrom is null;
        var records = !access.SiteLimited;
        return new(
        employee.Id,
        employee.FullName,
        employee.Email,
        employee.PositionTitle,
        employee.LifecycleStatus,
        employee.StartDate,
        employee.CreatedAt,
        records ? employee.CandidateId : null,
        access.Personal && employee.DateOfBirth is { } birth ? SensitiveMask.Date(birth) : null,
        contact ? employee.Phone : null,
        access.Personal && employee.Address is { } address ? SensitiveMask.Address(address) : null,
        contact ? employee.EmergencyContactName : null,
        contact ? employee.EmergencyContactPhone : null,
        contact ? employee.EmergencyContactRelationship : null,
        employee.UpdatedAt,
        employee.OffboardingDate,
        employee.EndDate,
        records ? employee.OffboardingNotes : null,
        documents,
        [.. history.Select(EmployeeHistoryEntry.From)],
        assignments,
        records ? EmployeePayrollResponse.From(employee, DateTimeOffset.UtcNow, access) : null,
        rehireOf,
        rehiredAs,
        contact ? access.Withheld() : [.. access.Withheld(), WithheldGroup.Contact],
        employee.Version,
        contactFrom);
    }

    // The earliest start among the assignments the member sees, when none of them has started yet.
    private static DateOnly? FirstDayAhead(IReadOnlyList<EmployeeSiteResponse> assignments, DateOnly today)
    {
        var first = assignments.Min(row => (DateOnly?)row.StartDate);
        return first > today ? first : null;
    }
}

/// <summary>
/// The payroll and right-to-work details of an employee, partly hidden like the candidate's: <c>irdNumberMasked</c> keeps the last
/// 3 digits, <c>bankAccountMasked</c> the last 4, <c>visaExpiryMasked</c> the year; tax code and KiwiSaver are only flagged as
/// provided. They are copied from the candidate when the worker is activated. The payroll details are read-only; the right to work
/// and the visa expiry date are recorded and corrected with <c>PUT api/admin/employees/{id}/right-to-work</c>.
/// The whole object is <c>null</c> for an employee that has none of them. <c>VisaExpired</c> is true when the visa
/// expiry date is before today in New Zealand (the same rule as the candidate's <c>visaExpired</c>). <c>VisaExpiresSoon</c> is
/// true when the visa has not expired and its expiry date is at most 90 days after today (the expiry date itself included). Both
/// are <c>null</c> when withheld (the caller lacks <c>sensitive_data.read</c>).
/// </summary>
public sealed record EmployeePayrollResponse(
    string? IrdNumberMasked,
    bool? TaxCodeProvided,
    bool? KiwiSaverProvided,
    string? BankAccountMasked,
    WorkRightsStatus? WorkRightsStatus,
    string? VisaExpiryMasked,
    bool? VisaExpired,
    bool? VisaExpiresSoon)
{
    // Without Personal, whether the object exists follows the visible work rights status alone: an object that is there with
    // nothing visible in it would reveal that a withheld value exists.
    private static bool IsEmpty(Employee employee, DetailAccess access) =>
        employee.WorkRightsStatus is null
        && (!access.Personal || (employee.IrdNumber is null && employee.TaxCode is null && employee.KiwiSaverStatus is null && employee.BankAccount is null));

    // The work rights status stays visible; everything else here is of the Personal group (AC-31.24).
    internal static EmployeePayrollResponse? From(Employee employee, DateTimeOffset now, DetailAccess access) =>
        IsEmpty(employee, access)
            ? null
            : new(
                access.Personal && employee.IrdNumber is { } ird ? SensitiveMask.Digits(ird, 3) : null,
                access.Personal ? employee.TaxCode is not null : null,
                access.Personal ? employee.KiwiSaverStatus is not null : null,
                access.Personal && employee.BankAccount is { } bank ? SensitiveMask.Digits(bank, 4) : null,
                employee.WorkRightsStatus,
                access.Personal && employee.VisaExpiryDate is { } visaExpiry ? SensitiveMask.Date(visaExpiry) : null,
                access.Personal ? WorkRights.VisaExpiredOn(employee.VisaExpiryDate, WorkCalendar.Today(now)) : null,
                access.Personal ? WorkRights.VisaExpiresSoonOn(employee.VisaExpiryDate, WorkCalendar.Today(now)) : null);
}

/// <summary>Expected business failures of the employee slices; the controller maps each to its HTTP status.</summary>
internal static class EmployeeErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "employee_not_found", "Employee not found.");

    // AC-03.33: reported under "email" so the edit form shows it next to the field.
    public static readonly Error EmailTaken = new(
        ErrorKind.Conflict, "employee_email_taken", "Another employee or candidate with this email already exists.", "email");

    public static readonly Error VersionConflict = new(
        ErrorKind.Conflict, "employee_changed", "This employee was changed after you opened the page. Nothing was saved.", "version");
}

internal static class EmployeeQueries
{
    /// <summary>
    /// The detail of an employee already loaded by the caller: its documents and its history, oldest entry first.
    /// Takes the entity rather than re-reading it, so a tracked employee keeps the values it holds. <paramref name="access"/> is
    /// required so no caller can build a detail without deciding what the member may read.
    /// </summary>
    public static async Task<EmployeeDetail> BuildDetailAsync(this HrDbContext db, Employee employee, DetailAccess access, CancellationToken ct)
    {
        if (access.SiteLimited)
        {
            // Documents, history and the links to other employments are left out for a limited member, and not even read.
            return EmployeeDetail.From(employee, [], [], await db.ListAssignmentsOfAsync(employee.Id, ct), null, null, access);
        }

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
            rehireOf, rehiredAs, access);
    }

    private static Task<EmployeeLink?> LinkAsync(this HrDbContext db, Expression<Func<Employee, bool>> match, CancellationToken ct) =>
        db.Employees.AsNoTracking().Where(match)
            .Select(row => new EmployeeLink(row.Id, row.FullName, row.StartDate, row.EndDate))
            .SingleOrDefaultAsync(ct);
}
