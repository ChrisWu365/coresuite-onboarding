using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>What the guard found for a member in an open tenant: the tenant and the member's role there.</summary>
/// <param name="Tenant">The tenant, with access.</param>
/// <param name="Permissions">Every permission that counts for this member: the role's, cut down when the member is limited to sites.</param>
/// <param name="SiteLimited">True when the member is limited to <paramref name="SiteIds"/>.</param>
/// <param name="SiteIds">The sites of a limited member; empty means nobody, and is empty without a limit.</param>
/// <param name="AccessVersion">The <see cref="Tenants.AccessVersion"/> of this access, the same as <c>me</c> gives.</param>
public sealed record MemberAccess(TenantSummary Tenant, IReadOnlySet<PermissionKey> Permissions, bool SiteLimited, IReadOnlyList<Guid> SiteIds, string AccessVersion);
