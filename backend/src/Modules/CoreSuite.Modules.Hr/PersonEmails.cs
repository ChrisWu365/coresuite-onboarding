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

    /// <summary>
    /// Takes a transaction-scoped advisory lock on the tenant and the normalized email. Two requests about the same address run one
    /// after the other, and the second sees what the first committed. The rule spans two tables, so no single unique
    /// index can enforce it; the lock does, and the unique index on employees is the backstop for that table.
    /// </summary>
    public static async Task LockEmailAsync(this HrDbContext db, string email, CancellationToken ct)
    {
        // The tenant is part of the key: the same address in two tenants is two people, so their requests need not wait for each other.
        // Built inside the statement, so the source scan can see that the tenant is in the key.
        var normalized = Normalize(email);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({db.RequiredTenantId()} || ':' || {normalized}, 0))", ct);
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
        db.Employees.Where(employee => EF.Property<string>(employee, IndexColumn) == fingerprint
            && employee.LifecycleStatus != LifecycleStatus.Inactive);

    /// <summary>
    /// A candidate other than <paramref name="exceptCandidateId"/> that is not rejected and not yet activated has the
    /// address. A rejected candidate does not block: the address may be invited again. An approved one does. An activated
    /// one (it has an employee) does not: the employee is the person now, and the candidate keeps its stored address as
    /// history while the employee may have moved to another.
    /// </summary>
    public static Task<bool> OpenCandidateHasEmailAsync(
        this HrDbContext db, IFieldProtector protector, string email, Guid? exceptCandidateId, CancellationToken ct)
    {
        var fingerprint = protector.FingerprintOf(email);
        return db.Candidates.AnyAsync(
            candidate => EF.Property<string>(candidate, IndexColumn) == fingerprint
                && candidate.Status != CandidateStatus.Rejected
                && candidate.ConvertedEmployeeId == null
                && candidate.Id != exceptCandidateId,
            ct);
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
