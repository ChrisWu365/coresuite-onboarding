using CoreSuite.SharedKernel;
using static CoreSuite.SharedKernel.PermissionKey;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// What a permission brings into a custom role by itself (<c>includes</c>) and what it asks to be chosen with it (<c>needs</c>).
/// The one definition: the server applies it when a role is saved, and the Roles page gets both maps from the server.
/// System roles do not use it, their permissions are listed in <see cref="RolePermissions"/>.
/// </summary>
public static class PermissionRules
{
    // Beyond "manage includes read". A screen that names people includes reading those people (AC-35.16), and inviting a
    // candidate picks a contract template.
    private static readonly Dictionary<PermissionKey, PermissionKey[]> AlsoIncludes = new()
    {
        [ContractsRead] = [EmployeesRead, CandidatesRead],
        [EmailsRead] = [EmployeesRead, CandidatesRead],
        [HsRead] = [EmployeesRead],
        [CandidatesManage] = [ContractTemplatesRead],
        // The export holds every area (slice 51, AC-51.1).
        [CompanyDataExport] = [CandidatesRead, EmployeesRead, ContractsRead, ContractTemplatesRead, HsRead, SitesRead, EmailsRead, MembersRead],
    };

    // Whoever invites a candidate chooses the address that gets a link opening all three groups of details (AC-35.17), so they
    // are chosen on purpose and never added silently. The
    // same for the export of the company's data, which holds those details and the log of who viewed them (AC-51.1).
    private static readonly Dictionary<PermissionKey, PermissionKey[]> Required = new()
    {
        [CandidatesManage] = [SensitiveDataRead, HealthRead, PayRead],
        [CompanyDataExport] = [SensitiveDataRead, HealthRead, PayRead, SensitiveViewsRead],
    };

    /// <summary>Everything the permission brings with it, directly or through another one, without itself.</summary>
    public static IReadOnlyList<PermissionKey> Includes(PermissionKey permission) =>
        [.. Complete([permission]).Where(included => included != permission).Order()];

    public static IReadOnlyList<PermissionKey> Needs(PermissionKey permission) => Required.GetValueOrDefault(permission) ?? [];

    /// <summary>The permissions plus everything they include.</summary>
    public static HashSet<PermissionKey> Complete(IEnumerable<PermissionKey> permissions)
    {
        var all = new HashSet<PermissionKey>();
        var open = new Stack<PermissionKey>(permissions);
        while (open.TryPop(out var permission))
        {
            if (!all.Add(permission))
            {
                continue;
            }

            foreach (var included in AlsoIncludes.GetValueOrDefault(permission) ?? [])
            {
                open.Push(included);
            }

            if (RolePermissions.ReadOf.TryGetValue(permission, out var read))
            {
                open.Push(read);
            }
        }

        return all;
    }

    /// <summary>What the chosen permissions need and the role does not hold.</summary>
    public static IReadOnlyList<PermissionKey> Missing(IReadOnlySet<PermissionKey> permissions) =>
        [.. permissions.SelectMany(Needs).Distinct().Where(needed => !permissions.Contains(needed)).Order()];
}
