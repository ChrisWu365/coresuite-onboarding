using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>A customer company. Users are global; <see cref="TenantMember"/> says which tenants a user may work in. Never deleted.</summary>
public sealed class Tenant : AuditableEntity
{
    public const int IdMaxLength = 64;
    public const int NameMaxLength = 200;

    /// <summary>A Guid as text (Finbuckle's tenant id is a string).</summary>
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}
