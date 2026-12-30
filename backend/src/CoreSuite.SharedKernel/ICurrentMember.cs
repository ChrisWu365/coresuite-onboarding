namespace CoreSuite.SharedKernel;

/// <summary>
/// The caller's permissions in the tenant of the current request, read from the database on this request by the tenant
/// middleware (never from the token). Empty outside a member request.
/// </summary>
public interface ICurrentMember
{
    /// <summary>Every permission the member's role holds in this tenant.</summary>
    IReadOnlySet<PermissionKey> Permissions { get; }

    /// <summary>True when the member is limited to some sites (slice 55).</summary>
    bool SiteLimited { get; }

    /// <summary>True when the member holds the permission.</summary>
    bool Has(PermissionKey permission);
}
