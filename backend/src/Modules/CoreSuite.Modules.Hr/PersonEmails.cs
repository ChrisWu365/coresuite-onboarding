using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Encryption;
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
    /// Takes a transaction-scoped advisory lock on the normalized email. Two requests about the same address run one
    /// after the other, and the second sees what the first committed. The rule spans two tables, so no single unique
    /// index can enforce it; the lock does, and the unique index on employees is the backstop for that table.
    /// </summary>
    public static async Task LockEmailAsync(this HrDbContext db, string email, CancellationToken ct)
    {
        var key = Normalize(email);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    /// <summary>An employee other than <paramref name="exceptEmployeeId"/> has the address.</summary>
    public static Task<bool> EmployeeHasEmailAsync(
        this HrDbContext db, IFieldProtector protector, string email, Guid? exceptEmployeeId, CancellationToken ct)
    {
        var fingerprint = protector.FingerprintOf(email);
        return db.Employees.AnyAsync(
            employee => EF.Property<string>(employee, IndexColumn) == fingerprint && employee.Id != exceptEmployeeId, ct);
    }

    /// <summary>
    /// A candidate other than <paramref name="exceptCandidateId"/> that is not rejected has the address. A rejected
    /// candidate does not block: the address may be invited again. Approved ones do (converted ones stay approved).
    /// </summary>
    public static Task<bool> OpenCandidateHasEmailAsync(
        this HrDbContext db, IFieldProtector protector, string email, Guid? exceptCandidateId, CancellationToken ct)
    {
        var fingerprint = protector.FingerprintOf(email);
        return db.Candidates.AnyAsync(
            candidate => EF.Property<string>(candidate, IndexColumn) == fingerprint
                && candidate.Status != CandidateStatus.Rejected
                && candidate.Id != exceptCandidateId,
            ct);
    }
}
