using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Roles;

/// <summary>Everything the Roles page shows.</summary>
/// <param name="Roles">Every role of the tenant: the system roles first (Owner, Admin, Member), then the custom roles by name.</param>
/// <param name="Permissions">Every permission that exists, with the rules a custom role follows.</param>
public sealed record RolesResponse(IReadOnlyList<RoleResponse> Roles, IReadOnlyList<PermissionInfo> Permissions);

/// <summary>A role of the tenant.</summary>
/// <param name="Id">The role id.</param>
/// <param name="Name">The role's name, unique in the tenant ignoring case.</param>
/// <param name="IsSystem">True for Owner, Admin and Member, which cannot be changed or deleted.</param>
/// <param name="Permissions">Every permission the role holds.</param>
/// <param name="MemberCount">How many active members hold the role. A role with members cannot be deleted.</param>
/// <param name="PendingInvitationCount">How many pending invitations offer the role, expired or not. Such a role cannot be deleted.</param>
/// <param name="Editable">True for a custom role whose permissions the caller all holds.</param>
/// <param name="Version">Sent back when the role is edited; an edit of an older version is refused.</param>
public sealed record RoleResponse(
    Guid Id,
    string Name,
    bool IsSystem,
    IReadOnlyList<PermissionKey> Permissions,
    int MemberCount,
    int PendingInvitationCount,
    bool Editable,
    uint Version);

/// <summary>A permission and how it behaves in a custom role.</summary>
/// <param name="Key">The permission.</param>
/// <param name="Includes">Permissions the server adds by itself when a role with this one is saved, directly or through another one.</param>
/// <param name="Needs">Permissions that must be chosen in the same role; they are never added by themselves.</param>
/// <param name="Grantable">True when the caller holds the permission and so may put it into a role.</param>
public sealed record PermissionInfo(
    PermissionKey Key,
    IReadOnlyList<PermissionKey> Includes,
    IReadOnlyList<PermissionKey> Needs,
    bool Grantable);

/// <summary>Why a roles request is refused.</summary>
public static class RolesErrors
{
    /// <summary>The role, or the caller, holds a permission the caller lacks, or the caller no longer holds <c>roles.manage</c>.</summary>
    public static readonly Error NotAllowed = PermissionErrors.PermissionDenied;

    public static readonly Error NameTaken = new(
        ErrorKind.Conflict, "role_name_taken", "Another role already has this name.", "name");

    public static readonly Error NotFound = new(
        ErrorKind.NotFound, "role_not_found", "That role was not found.");

    public static readonly Error SystemRole = new(
        ErrorKind.Conflict, "system_role", "A system role cannot be changed or deleted.",
        Extensions: new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "system_role" });

    public static readonly Error Stale = new(
        ErrorKind.Conflict, "role_stale", "Someone else changed this role. Reload it and try again.", "version",
        new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "role_stale" });

    /// <summary>A chosen permission needs others that were not chosen; the message names them in plain words.</summary>
    public static Error NeedsMissing(IEnumerable<PermissionKey> missing) => new(
        ErrorKind.Validation,
        "permission_needs_missing",
        $"Also choose the permissions to see {string.Join(", ", missing.Select(Words))}: the chosen ones need them in the same role.",
        "permissions");

    public static Error InUse(int memberCount, int pendingInvitationCount) => new(
        ErrorKind.Conflict, "role_in_use", "This role is in use and cannot be deleted.",
        Extensions: new Dictionary<string, object?>
        {
            [ResultControllerBase.ReasonExtension] = "role_in_use",
            ["memberCount"] = memberCount,
            ["pendingInvitationCount"] = pendingInvitationCount,
        });

    private static string Words(PermissionKey permission) => permission switch
    {
        PermissionKey.SensitiveDataRead => "personal details",
        PermissionKey.HealthRead => "health answers",
        PermissionKey.PayRead => "pay rates",
        _ => PermissionNames.Of(permission),
    };
}
