namespace CoreSuite.Modules.Identity.Security;

/// <summary>One append-only record of a security event on a user account. Not tenant-owned: a user is not.</summary>
public sealed class AuditLog
{
    private AuditLog()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public AuditAction Action { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static AuditLog Create(Guid userId, AuditAction action, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), UserId = userId, Action = action, OccurredAt = now.ToUniversalTime() };
}
