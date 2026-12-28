namespace CoreSuite.Modules.Identity.Tenants;

public static class RoleOrdering
{
    /// <summary>The order every list of roles is shown in: system roles first (Owner, Admin, Member), then the custom ones by name.</summary>
    public static IEnumerable<TenantRole> InDisplayOrder(this IEnumerable<TenantRole> roles) =>
        roles.OrderBy(role => role.SystemKey is null).ThenBy(role => role.SystemKey).ThenBy(role => role.Name, StringComparer.OrdinalIgnoreCase);
}
