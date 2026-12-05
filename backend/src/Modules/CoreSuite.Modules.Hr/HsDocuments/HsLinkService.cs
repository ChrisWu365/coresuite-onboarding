using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>A freshly issued link. The token exists only here and in the link; the database holds its hash.</summary>
public sealed record IssuedHsLink(string Token, string Url, DateTimeOffset ExpiresAt);

/// <summary>Issues an employee's H&amp;S link: a new token replaces the previous one, which stops working at once.</summary>
public sealed class HsLinkService(HrDbContext db, IConfiguration configuration)
{
    /// <summary>
    /// Upserts the employee's <c>hs_links</c> row inside the caller's transaction. The caller has share-locked the
    /// employee, so the eligibility it checked still holds when the new link is committed.
    /// </summary>
    public async Task<IssuedHsLink> IssueAsync(Guid employeeId, DateTimeOffset now, CancellationToken ct)
    {
        var token = CandidateToken.Generate();
        var link = HsLink.Issue(employeeId, token, now);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.hs_links (employee_id, token_hash, expires_at, created_at)
            VALUES ({link.EmployeeId}, {link.TokenHash}, {link.ExpiresAt}, {link.CreatedAt})
            ON CONFLICT (employee_id) DO UPDATE
            SET token_hash = EXCLUDED.token_hash, expires_at = EXCLUDED.expires_at, created_at = EXCLUDED.created_at
            """, ct);

        var publicUrl = configuration["App:PublicUrl"]?.TrimEnd('/');
        var baseUrl = string.IsNullOrWhiteSpace(publicUrl) ? CandidateLinkService.DevelopmentPublicUrl : publicUrl;
        return new IssuedHsLink(token, $"{baseUrl}/hs/{token}", link.ExpiresAt);
    }
}
