using CoreSuite.Modules.Identity.Security;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

internal static class TenantDeletionMails
{
    /// <summary>One email per member of the company, on the account email queue.</summary>
    public static async Task EnqueueForMembersAsync(
        this AccountEmailChannel emails, IdentityDbContext db, string tenantId, Func<string, AccountEmail> text, CancellationToken ct)
    {
        foreach (var address in await db.MemberAddressesAsync(tenantId, ct))
        {
            emails.Enqueue(text(address));
        }
    }

    public static Task<List<string>> MemberAddressesAsync(this IdentityDbContext db, string tenantId, CancellationToken ct) => (
        from member in db.TenantMembers
        where member.TenantId == tenantId
        join user in db.Users on member.UserId equals user.Id
        where user.Email != null
        select user.Email!).AsNoTracking().ToListAsync(ct);
}
