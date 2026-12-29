using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// What each system role may do, in code, so a new permission needs no data change. <c>Owner</c> holds every value of
/// <see cref="PermissionKey"/>, including ones added later; <c>Admin</c> everything except custom roles, the log of who viewed sensitive details and
/// the export of the company's data; <c>Member</c> only sees the areas. A <c>manage</c> permission includes the <c>read</c> of its area (<see cref="Expand"/>).
/// </summary>
public static class RolePermissions
{
    internal static readonly Dictionary<PermissionKey, PermissionKey> ReadOf = new Dictionary<PermissionKey, PermissionKey>
    {
        [PermissionKey.CandidatesManage] = PermissionKey.CandidatesRead,
        [PermissionKey.EmployeesManage] = PermissionKey.EmployeesRead,
        [PermissionKey.ContractsManage] = PermissionKey.ContractsRead,
        [PermissionKey.ContractTemplatesManage] = PermissionKey.ContractTemplatesRead,
        [PermissionKey.HsManage] = PermissionKey.HsRead,
        [PermissionKey.SitesManage] = PermissionKey.SitesRead,
        [PermissionKey.EmailsManage] = PermissionKey.EmailsRead,
        [PermissionKey.MembersInvite] = PermissionKey.MembersRead,
        [PermissionKey.MembersManage] = PermissionKey.MembersRead,
    };

    private static readonly HashSet<PermissionKey> Owner = new HashSet<PermissionKey>(Enum.GetValues<PermissionKey>());

    private static readonly HashSet<PermissionKey> Admin = Expand(Owner.Where(permission =>
        permission is not (PermissionKey.RolesManage or PermissionKey.SensitiveViewsRead or PermissionKey.CompanyDataExport)));

    private static readonly HashSet<PermissionKey> Member = new HashSet<PermissionKey>
    {
        PermissionKey.CandidatesRead,
        PermissionKey.EmployeesRead,
        PermissionKey.ContractsRead,
        PermissionKey.ContractTemplatesRead,
        PermissionKey.HsRead,
        PermissionKey.SitesRead,
        PermissionKey.EmailsRead,
    };

    public static IReadOnlySet<PermissionKey> For(SystemRole role) => role switch
    {
        SystemRole.Owner => Owner,
        SystemRole.Admin => Admin,
        SystemRole.Member => Member,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown system role."),
    };

    /// <summary>The given permissions plus the <c>read</c> permission each <c>manage</c> permission includes.</summary>
    public static HashSet<PermissionKey> Expand(IEnumerable<PermissionKey> permissions)
    {
        var all = new HashSet<PermissionKey>(permissions);
        foreach (var permission in all.ToList())
        {
            if (ReadOf.TryGetValue(permission, out var read))
            {
                all.Add(read);
            }
        }

        return all;
    }
}
