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
/// A role without <see cref="SystemKey"/> is a custom role of the tenant (slice 35).
/// </summary>
public sealed class TenantRole
{
    public const int NameMaxLength = 50;

    /// <summary>The unique index on <c>(tenant_id, lower(name))</c>.</summary>
    public const string UniqueNameIndex = "ux_tenant_roles_tenant_id_name";

    // Used by EF Core when it materializes a row.
    private TenantRole()
    {
    }

    public Guid Id { get; private set; }

    public string TenantId { get; private set; } = string.Empty;

    /// <summary>The role's name, shown to people; for a system role the name of <see cref="SystemKey"/>.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Which system role this is; null for a custom role.</summary>
    public SystemRole? SystemKey { get; private set; }

    /// <summary>The wire names stored for a custom role; always empty for a system role, whose permissions are in code.</summary>
    internal List<string> StoredPermissions { get; private set; } = [];

    /// <summary>Stored names that are no longer a permission; the next <see cref="Change"/> removes them.</summary>
    internal IReadOnlyList<string> UnknownPermissions => [.. StoredPermissions.Where(name => !PermissionNames.TryParse(name, out _))];

    /// <summary>The <c>xmin</c> token of the row, so that two edits of one role cannot overwrite each other.</summary>
    public uint Version { get; private set; }

    /// <summary>
    /// Every permission this role holds. A stored name that is no longer in <see cref="PermissionKey"/> gives no access and is
    /// no error (AC-35.12).
    /// </summary>
    public IReadOnlySet<PermissionKey> Permissions => SystemKey is { } key ? RolePermissions.For(key) : Known(StoredPermissions);

    internal static TenantRole CreateSystem(string tenantId, SystemRole key) =>
        new() { Id = Guid.CreateVersion7(), TenantId = tenantId, Name = key.ToString(), SystemKey = key };

    /// <summary>A role the tenant defines. The stored permissions are complete (<see cref="PermissionRules.Complete"/>).</summary>
    public static TenantRole CreateCustom(string tenantId, string name, IEnumerable<PermissionKey> permissions)
    {
        var role = new TenantRole { Id = Guid.CreateVersion7(), TenantId = tenantId };
        role.Apply(name, permissions);
        return role;
    }

    /// <summary>Replaces the name and the permissions of a custom role; a system role throws.</summary>
    public void Change(string name, IEnumerable<PermissionKey> permissions)
    {
        if (SystemKey is not null)
        {
            throw new DomainException(IdentityDbContext.SystemRoleLocked);
        }

        Apply(name, permissions);
    }

    // Everything is checked before anything is assigned, so a refused change leaves the role as it was.
    private void Apply(string name, IEnumerable<PermissionKey> permissions)
    {
        var trimmed = name.Trim();
        var complete = PermissionRules.Complete(permissions);
        if (trimmed.Length is 0 or > NameMaxLength)
        {
            throw new DomainException($"A role needs a name of at most {NameMaxLength} characters.");
        }

        if (complete.Count == 0 || PermissionRules.Missing(complete).Count > 0)
        {
            throw new DomainException("A role needs at least one permission, and every permission its chosen ones need.");
        }

        Name = trimmed;
        StoredPermissions = [.. complete.Order().Select(PermissionNames.Of)];
    }

    private static HashSet<PermissionKey> Known(IEnumerable<string> names)
    {
        var known = new HashSet<PermissionKey>();
        foreach (var name in names)
        {
            if (PermissionNames.TryParse(name, out var permission))
            {
                known.Add(permission);
            }
        }

        return known;
    }
}
