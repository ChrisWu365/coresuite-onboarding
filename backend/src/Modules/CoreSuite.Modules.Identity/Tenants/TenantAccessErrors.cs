using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>Why <see cref="TenantAccessGuard"/> refuses a request; all answer 403 with the code as <c>reason</c>.</summary>
public static class TenantAccessErrors
{
    public static readonly Error Required = new(
        ErrorKind.Forbidden, "tenant_required", "Name the tenant you work in.");

    /// <summary>The same answer for an unknown tenant and a tenant the user does not belong to, so a tenant id reveals nothing.</summary>
    public static readonly Error NotAllowed = new(
        ErrorKind.Forbidden, "tenant_forbidden", "You do not have access to this tenant.");

    /// <summary>The tenant is suspended (also when its expiry has passed as well).</summary>
    public static readonly Error Suspended = new(
        ErrorKind.Forbidden, "tenant_suspended", "Access for this company is suspended.");

    /// <summary>The tenant's expiry has been reached.</summary>
    public static readonly Error Expired = new(
        ErrorKind.Forbidden, "tenant_expired", "Access for this company has ended.");

    /// <summary>A portal link of a tenant without access: it says nothing about why (no suspension, no payment).</summary>
    public static readonly Error Unavailable = new(
        ErrorKind.Forbidden, "unavailable", "This page is not available right now. Please contact your employer.");

    /// <summary>The member's role does not hold a permission the endpoint needs; nothing ran and nothing changed.</summary>
    public static readonly Error PermissionDenied = new(
        ErrorKind.Forbidden, "permission_denied", "You do not have permission to do this.");
}
