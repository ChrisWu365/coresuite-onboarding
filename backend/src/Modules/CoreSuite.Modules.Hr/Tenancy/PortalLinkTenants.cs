using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr.Tenancy;

/// <summary>
/// Finds the tenant a portal link belongs to, from the hash of its token (candidate links in <c>candidates</c>, H&amp;S links in
/// <c>hs_links</c>). This is the only place that reads across tenants (AC-29.21, AC-30.9), because the link is all the request
/// has. It reads the tenant id and nothing else, in a DI scope of its own: a database context binds its tenant when it is
/// created, so the request's context must not be the one used here.
/// </summary>
public sealed class PortalLinkTenants(IServiceScopeFactory scopes)
{
    /// <summary>The signature of the database function the lookup calls, for the grant the application role needs.</summary>
    public const string Function = "tenant_of_portal_link(character)";

    /// <summary>The tenant that owns nothing: no row has an empty tenant id, so a request under it finds no data and answers 404 as for any unknown link.</summary>
    public const string UnknownLinkTenantId = "";

    /// <summary>The tenant of the link, or <see cref="UnknownLinkTenantId"/> for a token that matches no link.</summary>
    public async Task<string> FindAsync(string? token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return UnknownLinkTenantId;
        }

        var hash = CandidateToken.Hash(token);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        // Row-level security shows this context no row, as it has no tenant, so the lookup is a function owned by the table owner
        // that returns the tenant id of the one matching link and nothing else (no other column, no other row).
        var tenant = await db.Database.SqlQuery<string?>(
            $"""
            SELECT hr.tenant_of_portal_link({hash}) AS "Value"
            """).SingleAsync(ct);
        return tenant ?? UnknownLinkTenantId;
    }
}
