namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>A user's right to work in a tenant, with exactly one role there. Read from the database on every admin request, never from the token.</summary>
public sealed class TenantMember
{
    public string TenantId { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    /// <summary>The member's role; the database guarantees it belongs to <see cref="TenantId"/>.</summary>
    public Guid RoleId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
