using System.Linq.Expressions;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Employees;

/// <summary>
/// The rule behind each dashboard task about employees (AC-47.5). The dashboard counts from these queries and the employee list
/// filters by them, so the two cannot disagree. All reads go through the tenant-scoped sets.
/// </summary>
internal static class EmployeeTaskQueries
{
    // People who still work or are leaving.
    private static readonly Expression<Func<Employee, bool>> IsCurrentWorker = employee =>
        employee.LifecycleStatus == LifecycleStatus.Active || employee.LifecycleStatus == LifecycleStatus.OffboardingInProgress;

    /// <summary>
    /// The current workers with a visa expiry date. The date is encrypted at rest, so it cannot be compared in SQL: they are
    /// read (which decrypts them in memory) and filtered by <see cref="VisaExpired"/> and <see cref="VisaExpiresSoon"/>. One read serves both.
    /// </summary>
    public static Task<List<Employee>> WithVisaDateAsync(HrDbContext db, CancellationToken ct)
    {
        var column = Employee.VisaExpiryCiphertext;
        return db.Employees.AsNoTracking().Where(IsCurrentWorker)
            .Where(employee => EF.Property<string?>(employee, column) != null)
            .ToListAsync(ct);
    }

    /// <summary>Lapsed visas, longest first. A visa expiring today is still valid.</summary>
    public static List<Employee> VisaExpired(IEnumerable<Employee> workers, DateOnly today) =>
        SoonestFirst(workers.Where(employee => WorkRights.VisaExpiredOn(employee.VisaExpiryDate, today)));

    public static List<Employee> VisaExpiresSoon(IEnumerable<Employee> workers, DateOnly today) =>
        SoonestFirst(workers.Where(employee => WorkRights.VisaExpiresSoonOn(employee.VisaExpiryDate, today)));

    private static List<Employee> SoonestFirst(IEnumerable<Employee> employees) =>
        [.. employees.OrderBy(employee => employee.VisaExpiryDate).ThenBy(employee => employee.Id)];

    /// <summary>Current workers without a recorded right to work: imported people and records from before it was asked for.</summary>
    public static IQueryable<Employee> RightToWorkMissing(HrDbContext db)
    {
        var column = Employee.WorkRightsCiphertext;
        return db.Employees.AsNoTracking().Where(IsCurrentWorker).Where(employee => EF.Property<string?>(employee, column) == null);
    }

    /// <summary>Past means before today in New Zealand: on the last day itself the person still works.</summary>
    public static IQueryable<Employee> LastDayPassed(HrDbContext db, DateOnly today) =>
        db.Employees.AsNoTracking()
            .Where(employee => employee.LifecycleStatus == LifecycleStatus.OffboardingInProgress && employee.OffboardingDate < today);

    /// <summary>
    /// Employees with an employment contract awaiting signature (an onboarding agreement belongs to a candidate), each once, the
    /// longest waiting first. The lapse rule lives on the entity, so it is applied in memory instead of being copied into SQL.
    /// </summary>
    public static async Task<List<(Guid EmployeeId, DateTimeOffset? Since)>> ContractsAwaitingAsync(HrDbContext db, DateOnly today, CancellationToken ct)
    {
        var sent = await db.Contracts.AsNoTracking()
            .Where(contract => contract.Status == ContractStatus.Sent && contract.EmployeeId != null)
            .ToListAsync(ct);
        return [.. sent
            .Where(contract => contract.EffectiveStatus(today) == ContractStatus.Sent)
            .GroupBy(contract => contract.EmployeeId!.Value)
            .Select(group => (EmployeeId: group.Key, Since: group.Min(contract => contract.SentAt)))
            .OrderBy(row => row.Since).ThenBy(row => row.EmployeeId)];
    }

    /// <summary>
    /// <c>Active</c> employees who were never assigned at least one of the documents new workers get (no row of any version,
    /// whatever its status), for example after an import or after a document became mandatory (AC-54.33).
    /// </summary>
    public static IQueryable<Employee> MissingMandatoryHs(HrDbContext db)
    {
        var mandatory = db.HsDocuments.Where(HsDocument.IsActiveMandatory);
        return db.Employees.AsNoTracking().Where(employee => employee.LifecycleStatus == LifecycleStatus.Active
            && mandatory.Any(document => !db.HsAcknowledgements.Any(row => row.EmployeeId == employee.Id && row.HsDocumentId == document.Id)));
    }

    /// <summary>
    /// Pending acknowledgements of <c>Active</c> employees for the current version. A row of an older version is superseded
    /// (computed on read, domain rule 4): it can no longer be acknowledged, so there is nothing to chase.
    /// </summary>
    public static IQueryable<HsPendingRow> HsOutstanding(HrDbContext db) =>
        from acknowledgement in db.HsAcknowledgements.AsNoTracking()
        where acknowledgement.Status == HsAcknowledgementStatus.Pending
        join employee in db.Employees.AsNoTracking() on acknowledgement.EmployeeId equals employee.Id
        where employee.LifecycleStatus == LifecycleStatus.Active
        join document in db.HsDocuments.AsNoTracking() on acknowledgement.HsDocumentId equals document.Id
        where acknowledgement.DocumentVersion == document.CurrentVersion
        select new HsPendingRow
        {
            EmployeeId = employee.Id,
            FullName = employee.FullName,
            AssignedAt = acknowledgement.AssignedAt,
            DocumentId = document.Id,
            Title = document.Title,
            DocumentVersion = acknowledgement.DocumentVersion,
        };
}

/// <summary>One acknowledgement still to be chased.</summary>
internal sealed class HsPendingRow
{
    public Guid EmployeeId { get; init; }

    public required string FullName { get; init; }

    public DateTimeOffset AssignedAt { get; init; }

    public Guid DocumentId { get; init; }

    public required string Title { get; init; }

    public int DocumentVersion { get; init; }
}
