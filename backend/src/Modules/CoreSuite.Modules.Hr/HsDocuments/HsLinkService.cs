using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>A freshly issued link. The token exists only here and in the link; the database holds its hash.</summary>
public sealed record IssuedHsLink(string Token, string Url, DateTimeOffset ExpiresAt);

/// <summary>A link that exists only in memory: nothing is stored until <see cref="HsLinkService.StoreAsync"/>.</summary>
public sealed record PreparedHsLink(HsLink Link, IssuedHsLink Issued);

/// <summary>Issues an employee's H&amp;S link: a new token replaces the previous one, which stops working at once.</summary>
public sealed class HsLinkService(HrDbContext db, IConfiguration configuration)
{
    /// <summary>
    /// Upserts the employee's <c>hs_links</c> row inside the caller's transaction. The caller has share-locked the
    /// employee, so the eligibility it checked still holds when the new link is committed.
    /// </summary>
    public async Task<IssuedHsLink> IssueAsync(Guid employeeId, DateTimeOffset now, CancellationToken ct)
    {
        var prepared = Prepare(employeeId, now);
        await StoreAsync(prepared, ct);
        return prepared.Issued;
    }

    /// <summary>
    /// Makes a new token and its URL without touching the database. The batch sender prepares every link first and stores
    /// only those whose email the provider accepted, so a rejected email never replaces the employee's working link.
    /// </summary>
    public PreparedHsLink Prepare(Guid employeeId, DateTimeOffset now)
    {
        var token = CandidateToken.Generate();
        var link = HsLink.Issue(employeeId, token, now);
        var publicUrl = configuration["App:PublicUrl"]?.TrimEnd('/');
        var baseUrl = string.IsNullOrWhiteSpace(publicUrl) ? CandidateLinkService.DevelopmentPublicUrl : publicUrl;
        return new PreparedHsLink(link, new IssuedHsLink(token, $"{baseUrl}/hs/{token}", link.ExpiresAt));
    }

    /// <summary>Stores the prepared link's hash (upsert), replacing the employee's previous link.</summary>
    public async Task StoreAsync(PreparedHsLink prepared, CancellationToken ct)
    {
        var link = prepared.Link;
        var written = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.hs_links (tenant_id, employee_id, token_hash, expires_at, created_at)
            VALUES ({db.RequiredTenantId()}, {link.EmployeeId}, {link.TokenHash}, {link.ExpiresAt}, {link.CreatedAt})
            ON CONFLICT (employee_id) DO UPDATE
            SET token_hash = EXCLUDED.token_hash, expires_at = EXCLUDED.expires_at, created_at = EXCLUDED.created_at
            WHERE hr.hs_links.tenant_id = EXCLUDED.tenant_id
            """, ct);

        // The conflicting row of another tenant would make the upsert write nothing, and the caller would hand out a link that
        // matches no row. The employee is locked in this tenant, so this cannot happen; if it ever does, fail loudly.
        if (written != 1)
        {
            throw new InvalidOperationException($"The H&S link upsert wrote {written} rows instead of 1.");
        }
    }
}
