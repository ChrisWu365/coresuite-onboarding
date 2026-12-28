namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// One append-only record of a security event on a user account or a change to a tenant's members. Not tenant-owned: a user is not.
/// For account events <see cref="TenantId"/> and <see cref="SubjectId"/> stay empty and <see cref="UserId"/> is the account.
/// For member and role events <see cref="UserId"/> is the actor, <see cref="TenantId"/> the tenant and <see cref="SubjectId"/>
/// the member's user id, the invitation id or the role id.
/// </summary>
public sealed class AuditLog
{
    public const int NoteMaxLength = 500;

    private AuditLog()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public AuditAction Action { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public string? TenantId { get; private set; }

    public Guid? SubjectId { get; private set; }

    /// <summary>Why or what, for platform, role and member changes (the reason for a suspension, the old and new value); at most <see cref="NoteMaxLength"/> characters.</summary>
    public string? Note { get; private set; }

    public static AuditLog Create(Guid userId, AuditAction action, DateTimeOffset now, string? tenantId = null, Guid? subjectId = null, string? note = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Action = action,
            OccurredAt = now.ToUniversalTime(),
            TenantId = tenantId,
            SubjectId = subjectId,
            Note = note,
        };
}
