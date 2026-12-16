using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>Why <see cref="TenantAccessGuard"/> refuses a request; both answer 403 with the code as <c>reason</c>.</summary>
public static class TenantAccessErrors
{
    public static readonly Error Required = new(
        ErrorKind.Forbidden, "tenant_required", "Name the tenant you work in.");

    /// <summary>The same answer for an unknown tenant and a tenant the user does not belong to, so a tenant id reveals nothing.</summary>
    public static readonly Error NotAllowed = new(
        ErrorKind.Forbidden, "tenant_forbidden", "You do not have access to this tenant.");
}
