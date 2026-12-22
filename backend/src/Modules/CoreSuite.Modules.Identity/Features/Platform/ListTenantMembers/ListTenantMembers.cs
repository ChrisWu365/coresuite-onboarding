using CoreSuite.Modules.Identity.Platform;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Platform.ListTenantMembers;

/// <summary>
/// The members of one company for the platform page: who they are, their role and whether they have a second sign-in step (AC-34.24). Nothing
/// from the company's HR data is read here, and the caller's own row is marked so the page can leave it out of the reset.
/// </summary>
public sealed class ListTenantMembersHandler(IdentityDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<IReadOnlyList<PlatformMember>>> HandleAsync(string id, CancellationToken ct)
    {
        if (!await db.Tenants.AnyAsync(tenant => tenant.Id == id, ct))
        {
            return Result.Failure<IReadOnlyList<PlatformMember>>(PlatformErrors.TenantNotFound);
        }

        var caller = Guid.Parse(currentUser.RequireUserId());
        var rows = await (
            from member in db.TenantMembers
            where member.TenantId == id
            join user in db.Users on member.UserId equals user.Id
            join role in db.TenantRoles on new { member.TenantId, member.RoleId } equals new { role.TenantId, RoleId = role.Id }
            orderby member.CreatedAt, user.Email
            select new { user.Id, Email = user.Email ?? string.Empty, role.Name, role.SystemKey, user.TwoFactorEnabled }).AsNoTracking().ToListAsync(ct);
        return Result.Success<IReadOnlyList<PlatformMember>>([.. rows.Select(row => new PlatformMember(row.Id, row.Email, row.Name, row.SystemKey, row.TwoFactorEnabled, row.Id == caller))]);
    }
}
