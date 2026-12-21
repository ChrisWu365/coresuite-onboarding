using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// Loads a candidate for a change and locks its row (<c>SELECT … FOR UPDATE</c>) until the caller's transaction
/// ends. Every handler that changes a candidate from a request that can race another one loads it this way, so
/// two such requests run one after the other and the second sees what the first did: a double click does not
/// submit twice or store two files for one document type, and a new link issued while the candidate submits
/// with the old one cannot leave a submitted candidate with a fresh link. Call inside a transaction.
/// </summary>
internal static class CandidateLocks
{
    /// <summary>By the secret of the submission link (public endpoints). An unknown or replaced token finds nothing.</summary>
    public static async Task<Candidate?> LockCandidateByTokenAsync(this HrDbContext db, string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        // A request that waited for the lock re-checks the row it gets: if the token was replaced meanwhile,
        // PostgreSQL no longer returns the row.
        var tokenHash = LinkToken.Hash(token);
        return await SingleAsync(db.Candidates.FromSql($"SELECT * FROM hr.candidates WHERE tenant_id = {db.RequiredTenantId()} AND token_hash = {tokenHash} FOR UPDATE"), ct);
    }

    /// <summary>By id (admin endpoints).</summary>
    public static Task<Candidate?> LockCandidateByIdAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        SingleAsync(db.Candidates.FromSql($"SELECT * FROM hr.candidates WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} FOR UPDATE"), ct);

    /// <summary>
    /// Share-locks a candidate (<c>FOR SHARE</c>) for the email sender: an activation or a link change that needs the row
    /// waits until the send's transaction ends, so the candidate cannot leave the eligible statuses mid-send. Null when gone.
    /// </summary>
    public static Task<Candidate?> LockCandidateForUseAsync(this HrDbContext db, Guid id, CancellationToken ct) =>
        SingleAsync(db.Candidates.FromSql($"SELECT * FROM hr.candidates WHERE tenant_id = {db.RequiredTenantId()} AND id = {id} FOR SHARE"), ct);

    // Materialized before SingleOrDefault so the statement runs as written: composing over it would wrap it in a
    // subquery.
    private static async Task<Candidate?> SingleAsync(IQueryable<Candidate> locked, CancellationToken ct) =>
        (await locked.ToListAsync(ct)).SingleOrDefault();
}
