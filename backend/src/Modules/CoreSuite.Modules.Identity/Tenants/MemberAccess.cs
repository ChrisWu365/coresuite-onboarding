using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>What the guard found for a member in an open tenant: the tenant and the member's role there.</summary>
/// <param name="Tenant">The tenant, with access.</param>
/// <param name="Permissions">Every permission the role holds.</param>
public sealed record MemberAccess(TenantSummary Tenant, IReadOnlySet<PermissionKey> Permissions);
