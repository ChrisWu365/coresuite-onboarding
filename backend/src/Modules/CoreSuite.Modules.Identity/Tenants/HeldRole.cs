using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// The role a member holds together with what of it counts for that member: all of it, or what a limit to sites leaves (slice 55).
/// </summary>
public sealed record HeldRole(TenantRole Role, IReadOnlySet<PermissionKey> Permissions)
{
    public Guid Id => Role.Id;

    public SystemRole? SystemKey => Role.SystemKey;
}
