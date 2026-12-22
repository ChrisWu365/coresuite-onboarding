namespace CoreSuite.SharedKernel;

/// <summary>How an endpoint gets the tenant it works in.</summary>
public enum TenantAccessMode
{
    /// <summary>A signed-in member names the tenant in the <c>X-Tenant-Id</c> header; the guard checks the membership on every request.</summary>
    Member,

    /// <summary>A person without an account: the tenant comes from the portal link; a tenant without access answers 403 <c>unavailable</c> before any handler runs.</summary>
    PortalLink,

    /// <summary>The operator's area (<c>api/platform</c>): no tenant, but the account must hold the platform right, checked on every request.</summary>
    Platform,

    /// <summary>The endpoint needs no tenant (for example <c>GET /api/admin/me</c>, which lists the user's tenants).</summary>
    None,
}

/// <summary>
/// Endpoint metadata that says how the request gets its tenant. Set on the controller bases and on the few
/// controllers that differ; the most specific attribute wins. An <c>api/</c> endpoint without it fails a test,
/// so a new endpoint cannot skip the tenant check by accident.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class TenantAccessAttribute(TenantAccessMode mode) : Attribute
{
    /// <summary>The request header a <see cref="TenantAccessMode.Member"/> endpoint reads.</summary>
    public const string HeaderName = "X-Tenant-Id";

    public TenantAccessMode Mode { get; } = mode;
}
