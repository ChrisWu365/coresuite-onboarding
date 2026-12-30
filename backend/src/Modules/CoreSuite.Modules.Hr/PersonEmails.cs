using System.Linq.Expressions;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr;

/// <summary>
/// "Is this email already in use?" for the people the module knows. Emails are encrypted with a random nonce, so the
/// database cannot compare them; each row also keeps a blind index (<see cref="IFieldProtector.Fingerprint"/> of the
/// normalized email), and the lookups here are indexed equality queries on it: nothing is decrypted. Because a
/// check-then-insert races, the callers first take <see cref="LockEmailAsync"/> inside their transaction.
/// </summary>
internal static class PersonEmails
{
    public const string IndexColumn = "email_fingerprint";

    private const string Purpose = "email";

    public static readonly BlindIndex Index = new(IndexColumn, Purpose, Normalize);

    /// <summary>Surrounding whitespace and case are not significant.</summary>
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();

    public static string FingerprintOf(this IFieldProtector protector, string email) =>
        protector.Fingerprint(Normalize(email), Purpose);

    // A candidate that may still become an employee: not closed and not yet activated.
    private static readonly Expression<Func<Candidate, bool>> OpenWithoutEmployee =
        candidate => candidate.Status != CandidateStatus.Closed && candidate.ConvertedEmployeeId == null;

    /// <summary>
    /// Takes a transaction-scoped advisory lock on the tenant and the normalized email. Two requests about the same address run one
    /// after the other, and the second sees what the first committed. The rule spans two tables, so no single unique
    /// index can enforce it; the lock does, and the unique index on employees is the backstop for that table.
    /// </summary>
    public static Task LockEmailAsync(this HrDbContext db, string email, CancellationToken ct) => db.LockEmailsAsync([email], ct);

    /// <summary>
    /// The same lock for every address of a list, in one statement and in a fixed order. Only the import takes more than one,
    /// and only one import of a company runs at a time, so two requests never wait for each other's addresses.
    /// </summary>
    public static async Task LockEmailsAsync(this HrDbContext db, IEnumerable<string> emails, CancellationToken ct)
    {
        // The tenant is part of the key: the same address in two tenants is two people, so their requests need not wait for each other.
        // Built inside the statement, so the source scan can see that the tenant is in the key.
        var normalized = emails.Select(Normalize).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        await db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({db.RequiredTenantId()} || ':' || email, 0)) FROM unnest({normalized}) AS t(email)", ct);
    }

    /// <summary>
    /// An employed employee (onboarding, active or offboarding) other than <paramref name="exceptEmployeeId"/> has the
    /// address. An <c>Inactive</c> employee has left, so their address is free again; it is the same rule the unique index
    /// <c>ux_employees_email_fingerprint</c> enforces.
    /// </summary>
    public static Task<bool> EmployeeHasEmailAsync(
        this HrDbContext db, IFieldProtector protector, string email, Guid? exceptEmployeeId, CancellationToken ct)
    {
        return db.EmployedWithFingerprint(protector.FingerprintOf(email)).AnyAsync(employee => employee.Id != exceptEmployeeId, ct);
    }

    /// <summary>
    /// The one definition of "employed with this address": employees with the fingerprint whose status is not
    /// <c>Inactive</c>. The duplicate checks, the startup backfill's clash report and the filter of the unique index
    /// <c>ux_employees_email_fingerprint</c> all mean this set.
    /// </summary>
    public static IQueryable<Employee> EmployedWithFingerprint(this HrDbContext db, string fingerprint) =>
        db.EmployedWithFingerprints([fingerprint]);

    /// <summary>The same set for many addresses at once.</summary>
    public static IQueryable<Employee> EmployedWithFingerprints(this HrDbContext db, List<string> fingerprints) =>
        db.Employees.Where(employee => fingerprints.Contains(EF.Property<string>(employee, IndexColumn))
            && employee.LifecycleStatus != LifecycleStatus.Inactive);

    /// <summary>
    /// A candidate other than <paramref name="exceptCandidateId"/> that is not closed and not yet activated has the
    /// address. A closed candidate does not block: the address may be invited again. An approved one does. An activated
    /// one (it has an employee) does not: the employee is the person now, and the candidate keeps its stored address as
    /// history while the employee may have moved to another.
    /// </summary>
    public static Task<bool> OpenCandidateHasEmailAsync(
        this HrDbContext db, IFieldProtector protector, string email, Guid? exceptCandidateId, CancellationToken ct)
    {
        var fingerprint = protector.FingerprintOf(email);
        return db.Candidates.Where(OpenWithoutEmployee).AnyAsync(
            candidate => EF.Property<string>(candidate, IndexColumn) == fingerprint && candidate.Id != exceptCandidateId, ct);
    }

    /// <summary>
    /// Who holds each of many addresses, for the import: the employed person (also one who had the address before they came
    /// back), an open candidate, the latest former employee. Projections only, so nothing is decrypted.
    /// </summary>
    public static async Task<KnownPeople> FindByFingerprintsAsync(this HrDbContext db, List<string> fingerprints, CancellationToken ct)
    {
        var employees = await db.Employees.AsNoTracking()
            .Where(employee => fingerprints.Contains(EF.Property<string>(employee, IndexColumn)))
            .OrderByDescending(employee => employee.EndDate != null)
            .ThenByDescending(employee => employee.EndDate)
            .ThenByDescending(employee => employee.CreatedAt)
            .Select(employee => new { employee.Id, Fingerprint = EF.Property<string>(employee, IndexColumn), employee.LifecycleStatus })
            .ToListAsync(ct);
        var candidates = await db.Candidates.AsNoTracking()
            .Where(OpenWithoutEmployee)
            .Where(candidate => fingerprints.Contains(EF.Property<string>(candidate, IndexColumn)))
            .Select(candidate => EF.Property<string>(candidate, IndexColumn))
            .ToListAsync(ct);
        var current = employees.Where(row => row.LifecycleStatus != LifecycleStatus.Inactive).ToDictionary(row => row.Fingerprint, row => row.Id);
        var former = employees.Where(row => row.LifecycleStatus == LifecycleStatus.Inactive).ToList();
        var returned = await db.FindEmployedSuccessorsAsync([.. former.Select(row => row.Id)], ct);
        // Someone who came back and changed their email since still works here: importing them would create them twice.
        foreach (var row in former.Where(row => returned.ContainsKey(row.Id)))
        {
            current.TryAdd(row.Fingerprint, returned[row.Id]);
        }

        return new KnownPeople(
            current,
            candidates.ToHashSet(StringComparer.Ordinal),
            former.GroupBy(row => row.Fingerprint).ToDictionary(group => group.Key, group => group.First().Id));
    }

    /// <summary>
    /// For each of the ended employments that leads, over one or several returns (<see cref="Employee.PreviousEmployeeId"/>),
    /// to an employed record: that record. One statement, however long the chains are; <c>UNION</c> ends it on a cycle too.
    /// </summary>
    private static async Task<Dictionary<Guid, Guid>> FindEmployedSuccessorsAsync(this HrDbContext db, Guid[] formerIds, CancellationToken ct)
    {
        var found = await db.Database.SqlQuery<Successor>($"""
            WITH RECURSIVE chain AS (
                SELECT e.id AS former_id, e.id, e.lifecycle_status FROM hr.employees AS e
                WHERE e.tenant_id = {db.RequiredTenantId()} AND e.id = ANY({formerIds})
                UNION
                SELECT c.former_id, n.id, n.lifecycle_status FROM chain AS c
                JOIN hr.employees AS n ON n.previous_employee_id = c.id AND n.tenant_id = {db.RequiredTenantId()})
            SELECT former_id AS "FormerId", id AS "EmployedId" FROM chain WHERE lifecycle_status <> 'Inactive'
            """).ToListAsync(ct);
        return found.ToDictionary(row => row.FormerId, row => row.EmployedId);
    }

    private sealed record Successor(Guid FormerId, Guid EmployedId);

    /// <summary>The names of the list that an employed person has, ignoring case (as the database compares it).</summary>
    public static async Task<HashSet<string>> FindEmployedNamesAsync(this HrDbContext db, string[] names, CancellationToken ct)
    {
        var found = await db.Database.SqlQuery<string>($"""
            SELECT n.name AS "Value" FROM unnest({names}) AS n(name)
            WHERE EXISTS (
                SELECT 1 FROM hr.employees e
                WHERE e.tenant_id = {db.RequiredTenantId()} AND e.lifecycle_status <> 'Inactive' AND lower(e.full_name) = lower(n.name))
            """).ToListAsync(ct);
        return found.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// The ended employment a returning person continues: the most recent <c>Inactive</c> employee with this address that
    /// has not been rehired yet (a record is rehired at most once; the chain of returns ends at the latest record). Null for
    /// a first employment. One definition for the candidate's "previously employed" notice and the activation's link.
    /// </summary>
    public static Task<Guid?> FormerEmployeeIdAsync(this HrDbContext db, string fingerprint, CancellationToken ct) =>
        db.Employees.AsNoTracking()
            .Where(employee => EF.Property<string>(employee, IndexColumn) == fingerprint
                && employee.LifecycleStatus == LifecycleStatus.Inactive
                && !db.Employees.Any(next => next.PreviousEmployeeId == employee.Id))
            .OrderByDescending(employee => employee.EndDate != null)
            .ThenByDescending(employee => employee.EndDate)
            .ThenByDescending(employee => employee.CreatedAt)
            .Select(employee => (Guid?)employee.Id)
            .FirstOrDefaultAsync(ct);
}

/// <summary>The holders of a list of addresses, by fingerprint.</summary>
internal sealed record KnownPeople(
    IReadOnlyDictionary<string, Guid> Current, IReadOnlySet<string> OpenCandidates, IReadOnlyDictionary<string, Guid> Former);
