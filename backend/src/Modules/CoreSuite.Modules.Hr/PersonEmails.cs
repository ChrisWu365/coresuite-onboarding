using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr;

/// <summary>
/// "Is this email already in use?" for the people the module knows. Emails are encrypted with a random nonce, so the
/// database cannot compare them: the stored values are read and decrypted here, which is fine at this scale. Because
/// a read-then-insert races, the callers first take <see cref="LockEmailAsync"/> inside their transaction.
/// </summary>
internal static class PersonEmails
{
    /// <summary>Surrounding whitespace and case are not significant.</summary>
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();

    /// <summary>
    /// Takes a transaction-scoped advisory lock on the normalized email. Two requests about the same address run one
    /// after the other, and the second sees what the first committed. No unique index is possible on ciphertext, and
    /// a lock needs no migration even when duplicates already exist.
    /// </summary>
    public static async Task LockEmailAsync(this HrDbContext db, string email, CancellationToken ct)
    {
        var key = Normalize(email);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    public static async Task<bool> EmployeeHasEmailAsync(this HrDbContext db, IFieldProtector protector, string email, CancellationToken ct)
    {
        var column = EmailColumn(Employee.ProtectedFields);
        var rows = await db.Employees
            .Select(employee => new Stored(employee.Id, EF.Property<string>(employee, column)))
            .ToListAsync(ct);
        return Matches(rows, email, protector, EmployeeConfiguration.Table, Employee.ProtectedFields);
    }

    /// <summary>A rejected candidate does not block: the address may be invited again. Approved ones do (converted ones stay approved).</summary>
    public static async Task<bool> OpenCandidateHasEmailAsync(this HrDbContext db, IFieldProtector protector, string email, CancellationToken ct)
    {
        var column = EmailColumn(Candidate.ProtectedFields);
        var rows = await db.Candidates
            .Where(candidate => candidate.Status != CandidateStatus.Rejected)
            .Select(candidate => new Stored(candidate.Id, EF.Property<string>(candidate, column)))
            .ToListAsync(ct);
        return Matches(rows, email, protector, CandidateConfiguration.Table, Candidate.ProtectedFields);
    }

    private static string EmailColumn<TEntity>(IReadOnlyList<Encryption.ProtectedField<TEntity>> fields) =>
        fields.Single(field => field.Column == "email").ShadowProperty;

    private static bool Matches<TEntity>(
        List<Stored> rows, string email, IFieldProtector protector, string table, IReadOnlyList<Encryption.ProtectedField<TEntity>> fields)
    {
        var wanted = Normalize(email);
        var field = fields.Single(candidate => candidate.Column == "email");
        return rows.Any(row => Normalize(protector.Unprotect(row.Ciphertext, field.Context(table, row.Id))) == wanted);
    }

    private sealed record Stored(Guid Id, string Ciphertext);
}
