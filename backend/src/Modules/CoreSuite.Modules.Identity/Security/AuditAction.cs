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

    /// <summary>Written by hand in the documented SQL step for a member who lost phone and recovery codes.</summary>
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
}
