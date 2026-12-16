namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>A user's right to work in a tenant. Read from the database on every admin request, never from the token.</summary>
public sealed class TenantMember
{
    public string TenantId { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
