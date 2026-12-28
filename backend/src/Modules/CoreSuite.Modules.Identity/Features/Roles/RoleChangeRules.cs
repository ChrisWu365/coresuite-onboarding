using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Roles;

/// <summary>A locked custom role and the caller's own role, both read after the lock.</summary>
public sealed record LockedRole(TenantRole Role, TenantRole Caller);

/// <summary>What creating, editing and deleting a role refuse, in the order they refuse it.</summary>
public static class RoleChangeRules
{
    /// <summary>
    /// Locks the role of this tenant, then checks with the caller read after the lock: still holds <c>roles.manage</c> (403),
    /// the role exists (404), is custom (409), is the <paramref name="version"/> the caller read (409, edits only) and holds
    /// nothing the caller lacks (403, also when the change would only take permissions away, AC-35.19).
    /// </summary>
    public static async Task<Result<LockedRole>> LockForChangeAsync(
        this IdentityDbContext db, string tenantId, Guid actor, Guid id, uint? version, CancellationToken ct)
    {
        var role = version is null
            ? await db.LockRoleForDeletionAsync(tenantId, id, ct)
            : await db.LockRoleForEditAsync(tenantId, id, ct);
        var caller = await db.RoleOfAsync(tenantId, actor, ct);
        var error = (caller, role) switch
        {
            (null, _) => RolesErrors.NotAllowed,
            _ when !caller.Permissions.Contains(PermissionKey.RolesManage) => RolesErrors.NotAllowed,
            (_, null) => RolesErrors.NotFound,
            _ when role.SystemKey is not null => RolesErrors.SystemRole,
            _ when version is not null && role.Version != version => RolesErrors.Stale,
            _ when !role.Permissions.All(caller.Permissions.Contains) => RolesErrors.NotAllowed,
            _ => null,
        };
        return error is null ? Result.Success(new LockedRole(role!, caller!)) : Result.Failure<LockedRole>(error);
    }

    /// <summary>
    /// The permissions a request asks for, completed; 403 when the caller lacks one of them (AC-35.5), then 400 when a needed
    /// one is missing (AC-35.17). The validator has refused unknown names before.
    /// </summary>
    public static Result<HashSet<PermissionKey>> Requested(TenantRole caller, IReadOnlyList<string> names)
    {
        var chosen = names.Select(name => PermissionNames.TryParse(name, out var permission)
            ? permission
            : throw new InvalidOperationException("The request validator lets only known permissions through."));
        var complete = PermissionRules.Complete(chosen);
        if (!complete.All(caller.Permissions.Contains))
        {
            return Result.Failure<HashSet<PermissionKey>>(RolesErrors.NotAllowed);
        }

        var missing = PermissionRules.Missing(complete);
        return missing.Count > 0 ? Result.Failure<HashSet<PermissionKey>>(RolesErrors.NeedsMissing(missing)) : Result.Success(complete);
    }
}
