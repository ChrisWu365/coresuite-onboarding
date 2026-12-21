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
}
