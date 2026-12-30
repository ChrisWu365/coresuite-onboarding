using CoreSuite.SharedKernel;
using static CoreSuite.SharedKernel.PermissionKey;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>What a member who is limited to some sites may do (slice 55): their role, cut down to <see cref="Allowed"/>.</summary>
public static class SiteLimitRules
{
    public static readonly IReadOnlySet<PermissionKey> Allowed = new HashSet<PermissionKey> { EmployeesRead, SitesRead, HsRead, HsManage };

    /// <summary>The permissions that count: all of the role's, or with a limit only the allowed ones.</summary>
    public static HashSet<PermissionKey> Effective(IEnumerable<PermissionKey> role, bool siteLimited) =>
        [.. siteLimited ? role.Where(Allowed.Contains) : role];
}
