using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Identity.Tenants;

internal sealed class TenantRoleConfiguration : IEntityTypeConfiguration<TenantRole>
{
    public void Configure(EntityTypeBuilder<TenantRole> builder)
    {
        builder.ToTable("tenant_roles", table => table.HasCheckConstraint(
            "ck_tenant_roles_system_permissions", "system_key IS NULL OR cardinality(permissions) = 0"));
        builder.HasKey(role => role.Id);
        builder.Property(role => role.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(role => role.TenantId).HasColumnName("tenant_id").HasMaxLength(Tenant.IdMaxLength);
        builder.Property(role => role.Name).HasColumnName("name").HasMaxLength(TenantRole.NameMaxLength);
        builder.Property(role => role.SystemKey).HasColumnName("system_key").HasConversion<string>().HasMaxLength(20);
        builder.Property(role => role.StoredPermissions).HasColumnName("permissions").HasDefaultValueSql("'{}'::text[]");
        // Npgsql never creates the system column (docs/rules/01 section 5).
        builder.Property(role => role.Version).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        // The target of the members' composite foreign key, so a role always belongs to its member's tenant.
        builder.HasAlternateKey(role => new { role.TenantId, role.Id }).HasName("ak_tenant_roles_tenant_id_id");
        // The unique name index is on (tenant_id, lower(name)), which EF cannot model: hand-written SQL in Slice35CustomRoles.
        builder.HasIndex(role => new { role.TenantId, role.SystemKey }).IsUnique().HasDatabaseName("ux_tenant_roles_tenant_id_system_key");
    }
}
