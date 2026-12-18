namespace CoreSuite.Modules.Identity.Security;

/// <summary>Writes one <see cref="AuditLog"/> row. Never given a password, token or address: the row holds the user id, the action and the time.</summary>
public sealed class AccountAudit(IdentityDbContext db, TimeProvider time)
{
    public async Task RecordAsync(Guid userId, AuditAction action)
    {
        db.AuditLogs.Add(AuditLog.Create(userId, action, time.GetUtcNow()));
        await db.SaveChangesAsync();
    }
}
