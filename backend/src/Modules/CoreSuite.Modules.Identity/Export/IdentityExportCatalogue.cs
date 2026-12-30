using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Export;

/// <summary>How a kind of history entry appears in the export of a company.</summary>
public enum HistoryTreatment
{
    Exported,

    /// <summary>Done by the CoreSuite administrator for the company: without their name and their note (AC-51.7).</summary>
    ExportedWithoutActor,

    /// <summary>About an account or the operator's own records.</summary>
    LeftOut,
}

/// <summary>What the export holds of the accounts and memberships; a test compares it with the database (AC-51.9).</summary>
public static class IdentityExportCatalogue
{
    private const string Account = "sign-in data of the account";

    public static readonly ExportTableSpec Company = new("company", "tenants", "The company.", ["id", "name", "status", "reply_to", "expires_at", "created_at", "updated_at"])
    {
        LeftOut = new Dictionary<string, string>
        {
            ["created_by"] = "the operator's record",
            ["updated_by"] = "the operator's record",
            ["status_before_leaving"] = "the operator's record",
        },
    };

    public static readonly ExportTableSpec Members = new("members", "tenant_members", "Members of the company (user_id, role_id).", ["user_id", "role_id", "created_at", "site_limited", "site_ids"])
    {
        Derived = ["email"],
    };

    public static readonly ExportTableSpec Roles = new("roles", "tenant_roles", "Roles with their permissions.", ["id", "name", "system_key", "permissions"]);

    public static readonly ExportTableSpec Invitations = new(
        "invitations", "tenant_invitations", "Invitations of members (role_id).",
        ["id", "email", "role_id", "status", "expires_at", "invited_by", "by_platform", "created_at", "created_by", "updated_at", "updated_by",
            "site_limited", "site_ids"])
    {
        LeftOut = new Dictionary<string, string>
        {
            ["token_hash"] = "a hash of a private link",
            ["normalized_email"] = "a copy of email used to find duplicates",
        },
    };

    public static readonly ExportTableSpec MemberHistory = new(
        "member_history", "audit_logs", "Changes to members, invitations and roles. actor is an account id or the CoreSuite administrator.",
        ["id", "action", "occurred_at", "subject_id", "note"])
    {
        Derived = ["actor"],
        LeftOut = new Dictionary<string, string> { ["user_id"] = "shown as actor" },
    };

    public static readonly ExportTableSpec Accounts = new(
        "accounts", "AspNetUsers", "Turns the account ids of current and former members into email addresses.", ["Id", "Email"])
    {
        LeftOut = new[]
        {
            "AccessFailedCount", "ConcurrencyStamp", "EmailConfirmed", "LockoutEnabled", "LockoutEnd", "NormalizedEmail", "NormalizedUserName",
            "PasswordHash", "PhoneNumber", "PhoneNumberConfirmed", "SecurityStamp", "TwoFactorEnabled", "UserName",
        }.ToDictionary(column => column, _ => Account),
    };

    public static readonly IReadOnlyList<ExportTableSpec> Tables = [Company, Members, Roles, Invitations, MemberHistory, Accounts];

    public static readonly IReadOnlyDictionary<string, string> LeftOutTables = new Dictionary<string, string>
    {
        ["AspNetRoles"] = "not used",
        ["AspNetRoleClaims"] = "not used",
        ["AspNetUserRoles"] = "not used",
        ["AspNetUserClaims"] = Account,
        ["AspNetUserLogins"] = Account,
        ["AspNetUserTokens"] = "two-factor secrets and recovery codes",
        ["authenticator_steps"] = Account,
        ["platform_admins"] = "the operator's record",
        ["tenant_deletions"] = "the operator's record",
        ["OpenIddictApplications"] = "sign-in of the application",
        ["OpenIddictAuthorizations"] = "sign-in of the application",
        ["OpenIddictScopes"] = "sign-in of the application",
        ["OpenIddictTokens"] = "sign-in tokens",
    };

    private const string AccountEvent = "an event of a sign-in account, not of the company";
    private const string CompanyRecord = "the operator's record of the company's name, status, expiry and reply address";

    /// <summary>Why each kind of history that is left out is left out; the README says it.</summary>
    public static readonly IReadOnlyDictionary<AuditAction, string> LeftOutHistory = new[]
    {
        AuditAction.PasswordChanged, AuditAction.PasswordReset, AuditAction.AccountLocked, AuditAction.TwoFactorEnabled,
        AuditAction.TwoFactorMoved, AuditAction.RecoveryCodeUsed, AuditAction.RecoveryCodesRenewed, AuditAction.PlatformAdminGranted,
    }.ToDictionary(action => action, _ => AccountEvent).Concat(new[]
    {
        AuditAction.TenantCreated, AuditAction.TenantRenamed, AuditAction.TenantActivated, AuditAction.TenantMarkedPastDue,
        AuditAction.TenantSuspended, AuditAction.TenantExpiryChanged, AuditAction.TenantReplyToChanged,
        AuditAction.TenantDeletionScheduled, AuditAction.TenantDeletionCancelled,
    }.ToDictionary(action => action, _ => CompanyRecord)).ToDictionary();

    public static readonly IReadOnlyDictionary<AuditAction, HistoryTreatment> History = Sorted();

    /// <summary>The lines of the README about what is left out beyond single columns (AC-51.8).</summary>
    public static IReadOnlyList<string> LeftOutLines =>
    [
        .. LeftOutTables.GroupBy(table => table.Value)
            .Select(group => $"tables {string.Join(", ", group.Select(table => table.Key))}: {group.Key}"),
        .. LeftOutHistory.GroupBy(kind => kind.Value)
            .Select(group => $"history of {string.Join(", ", group.Select(kind => kind.Key))}: {group.Key}"),
        "history of " + string.Join(", ", History.Where(kind => kind.Value == HistoryTreatment.ExportedWithoutActor).Select(kind => kind.Key))
            + ", and invited_by and created_by of an invitation the CoreSuite administrator made: kept without the name and the note "
            + "of the administrator",
        "history of InvitationResent and InvitationRevoked of an invitation the CoreSuite administrator made, and its updated_by: "
            + "the person is named only when they are or were a member of your company",
    ];

    // Every kind is named: one that is not here fails a test (AC-51.9).
    private static Dictionary<AuditAction, HistoryTreatment> Sorted()
    {
        var sorted = new Dictionary<AuditAction, HistoryTreatment>();
        Put(HistoryTreatment.Exported,
            AuditAction.MemberInvited, AuditAction.InvitationResent, AuditAction.InvitationRevoked, AuditAction.InvitationAccepted,
            AuditAction.MemberRoleChanged, AuditAction.MemberRemoved, AuditAction.MemberLeft, AuditAction.RoleCreated,
            AuditAction.RoleChanged, AuditAction.RoleDeleted, AuditAction.MemberSitesChanged);
        Put(HistoryTreatment.ExportedWithoutActor,
            AuditAction.TenantOwnerInvited, AuditAction.TenantOwnerReplacementInvited, AuditAction.TwoFactorReset);
        Put(HistoryTreatment.LeftOut, [.. LeftOutHistory.Keys]);
        return sorted;

        void Put(HistoryTreatment treatment, params AuditAction[] actions)
        {
            foreach (var action in actions)
            {
                sorted.Add(action, treatment);
            }
        }
    }
}
