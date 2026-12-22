using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Platform;

/// <summary>Answers whether an account holds the platform right. Read from the database on every request, never from the token (AC-34.4).</summary>
public sealed class PlatformAccess(IdentityDbContext db)
{
    public async Task<bool> IsAdminAsync(string? userId, CancellationToken cancellationToken) =>
        Guid.TryParse(userId, out var user) && await db.PlatformAdmins.AnyAsync(admin => admin.UserId == user, cancellationToken);
}
