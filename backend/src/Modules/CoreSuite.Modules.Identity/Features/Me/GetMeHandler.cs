using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Me;

/// <summary>Builds the <see cref="MeResponse"/>: the token's facts plus the user's tenants, read from the database.</summary>
public sealed class GetMeHandler(IdentityDbContext db)
{
    public async Task<MeResponse> HandleAsync(
        string? userId, string email, IReadOnlyList<string> roles, CancellationToken cancellationToken)
    {
        IReadOnlyList<TenantSummary> tenants = [];
        if (Guid.TryParse(userId, out var user))
        {
            var rows = await (
                from member in db.TenantMembers
                where member.UserId == user
                join tenant in db.Tenants on member.TenantId equals tenant.Id
                orderby tenant.Name, tenant.Id
                select tenant).AsNoTracking().ToListAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            tenants = [.. rows.Select(tenant => new TenantSummary(tenant.Id, tenant.Name, tenant.Status, tenant.IsOpenOn(now)))];
        }

        return new MeResponse(userId ?? string.Empty, email, roles, tenants);
    }
}
