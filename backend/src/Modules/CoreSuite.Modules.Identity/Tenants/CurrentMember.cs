using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// The permissions of the caller in this request's tenant. The tenant middleware sets them once, from the same query that
/// checked the membership; handlers read them through <see cref="ICurrentMember"/>.
/// </summary>
public sealed class CurrentMember : ICurrentMember
{
    public IReadOnlySet<PermissionKey> Permissions { get; private set; } = new HashSet<PermissionKey>();

    public bool Has(PermissionKey permission) => Permissions.Contains(permission);

    public void Set(IReadOnlySet<PermissionKey> permissions) => Permissions = permissions;
}
