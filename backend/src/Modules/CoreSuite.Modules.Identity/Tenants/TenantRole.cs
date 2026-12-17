using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>The three roles every tenant has. Stored by name in <c>system_key</c>; what each may do is in <see cref="RolePermissions"/>.</summary>
public enum SystemRole
{
    Owner,
    Admin,
    Member,
}

/// <summary>
/// A role of one tenant (ASP.NET Identity role names are global, so tenant roles live in their own table). System roles are
/// created with the tenant and never change: <see cref="IdentityDbContext"/> refuses to save a changed or deleted one.
/// </summary>
public sealed class TenantRole
{
    public const int NameMaxLength = 50;

    // Used by EF Core when it materializes a row.
    private TenantRole()
    {
    }

    public Guid Id { get; private set; }

    public string TenantId { get; private set; } = string.Empty;

    /// <summary>The role's name, shown to people; for a system role the name of <see cref="SystemKey"/>.</summary>
    public string Name { get; private set; } = string.Empty;

    public SystemRole SystemKey { get; private set; }

    /// <summary>Every permission this role holds.</summary>
    public IReadOnlySet<PermissionKey> Permissions => RolePermissions.For(SystemKey);

    internal static TenantRole CreateSystem(string tenantId, SystemRole key) =>
        new() { Id = Guid.CreateVersion7(), TenantId = tenantId, Name = key.ToString(), SystemKey = key };
}
