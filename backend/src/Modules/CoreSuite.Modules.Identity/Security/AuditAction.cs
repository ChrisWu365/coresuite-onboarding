namespace CoreSuite.Modules.Identity.Security;

/// <summary>What happened to an account's security, written to <see cref="AuditLog"/>. Stored as text.</summary>
public enum AuditAction
{
    PasswordChanged,
    PasswordReset,
    AccountLocked,
    TwoFactorEnabled,
    TwoFactorMoved,
    RecoveryCodeUsed,
    RecoveryCodesRenewed,

    /// <summary>A platform administrator reset a member's second sign-in step (slice 42); the note is the reason.</summary>
    TwoFactorReset,

    MemberInvited,
    InvitationResent,
    InvitationRevoked,

    /// <summary>The actor is the accepting user, the subject the invitation.</summary>
    InvitationAccepted,
    MemberRoleChanged,
    MemberRemoved,

    /// <summary>A member removed themselves.</summary>
    MemberLeft,

    /// <summary>A member was limited to sites, the limit changed, or it was removed (slice 55).</summary>
    MemberSitesChanged,

    /// <summary>The platform right was given to an account (first set-up, or the one-time grant when slice 34 arrived).</summary>
    PlatformAdminGranted,
    TenantCreated,
    TenantRenamed,
    TenantActivated,
    TenantMarkedPastDue,
    TenantSuspended,
    TenantExpiryChanged,

    /// <summary>A platform administrator invited a tenant's first Owner; the subject is the invitation.</summary>
    TenantOwnerInvited,

    /// <summary>A platform administrator invited a replacement Owner while the company has Owners; the subject is the invitation, the note the reason.</summary>
    TenantOwnerReplacementInvited,

    /// <summary>A platform administrator set or cleared the reply-to address; the note is the new address, empty when cleared.</summary>
    TenantReplyToChanged,

    /// <summary>A custom role was created; the subject is the role (slice 35).</summary>
    RoleCreated,

    /// <summary>A custom role's name or permissions changed; the subject is the role.</summary>
    RoleChanged,

    /// <summary>A custom role was deleted; the subject is the role, the note keeps its name.</summary>
    RoleDeleted,

    /// <summary>A platform administrator asked for the deletion of a company (slice 60).</summary>
    TenantDeletionScheduled,

    /// <summary>A platform administrator cancelled the deletion of a company.</summary>
    TenantDeletionCancelled,
}
