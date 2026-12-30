using Finbuckle.MultiTenant.Abstractions;

namespace CoreSuite.Modules.Hr.Tenancy;

/// <summary>
/// Which people a database connection shows (slice 55): everyone of the tenant, or those at some sites. It travels with the
/// tenant (<see cref="HrTenant"/>), and row-level security enforces it (the <c>site_limit</c> policies).
/// </summary>
public sealed class SiteScope
{
    private SiteScope(IReadOnlyList<Guid>? siteIds) => SiteIds = siteIds;

    /// <summary>No limit. Set only for work that no limited member stands behind, and for members without a limit.</summary>
    public static SiteScope Everyone { get; } = new(null);

    /// <summary>The sites of a limit (empty means nobody); <c>null</c> for <see cref="Everyone"/>.</summary>
    public IReadOnlyList<Guid>? SiteIds { get; }

    public static SiteScope Only(IEnumerable<Guid> siteIds) => new([.. siteIds]);
}

/// <summary>
/// A tenant together with its <see cref="SiteScope"/>. A context whose tenant is a plain <see cref="TenantInfo"/> says nothing
/// about the scope, so its connections show no person and no site.
/// </summary>
public sealed class HrTenant : TenantInfo
{
    public required SiteScope SiteScope { get; init; }

    public static HrTenant Of(string tenantId, SiteScope scope, string? name = null) =>
        new() { Id = tenantId, Identifier = tenantId, Name = name, SiteScope = scope };
}
