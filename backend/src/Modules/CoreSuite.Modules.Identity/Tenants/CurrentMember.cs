using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// The tenant and the permissions of the caller in this request's tenant. The tenant middleware sets them once, from the same
/// query that checked the membership; handlers read the permissions through <see cref="ICurrentMember"/>, and the members
/// handlers of this module read <see cref="TenantId"/> (Identity tables carry no row-level security, so they name it themselves).
/// </summary>
public sealed class CurrentMember : ICurrentMember
{
    public IReadOnlySet<PermissionKey> Permissions { get; private set; } = new HashSet<PermissionKey>();

    /// <summary>The tenant of the request; empty outside a member request.</summary>
    public string TenantId { get; private set; } = string.Empty;

    public bool Has(PermissionKey permission) => Permissions.Contains(permission);

    public bool SiteLimited { get; private set; }

    public void Set(IReadOnlySet<PermissionKey> permissions, bool siteLimited)
    {
        Permissions = permissions;
        SiteLimited = siteLimited;
    }

    public void SetTenant(string tenantId) => TenantId = tenantId;
}
