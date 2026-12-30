using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Identity.Tenants;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("tenants");
        builder.HasKey(tenant => tenant.Id);
        builder.Property(tenant => tenant.Id).HasColumnName("id").HasMaxLength(Tenant.IdMaxLength).ValueGeneratedNever();
        builder.Property(tenant => tenant.Name).HasColumnName("name").HasMaxLength(Tenant.NameMaxLength);
        builder.Property(tenant => tenant.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(tenant => tenant.StatusBeforeLeaving).HasColumnName("status_before_leaving").HasConversion<string>().HasMaxLength(20);
        builder.Property(tenant => tenant.ExpiresAt).HasColumnName("expires_at");
        builder.Property(tenant => tenant.ReplyTo).HasColumnName("reply_to").HasMaxLength(Tenant.ReplyToMaxLength);
        // xmin token (docs/rules/01-backend-dotnet.md section 5). The unique index on lower(name), ux_tenants_name_lower, is hand-written SQL in the migration.
        builder.Property(tenant => tenant.Version).HasColumnName("xmin").HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.Property(tenant => tenant.CreatedAt).HasColumnName("created_at");
        builder.Property(tenant => tenant.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(tenant => tenant.UpdatedAt).HasColumnName("updated_at");
        builder.Property(tenant => tenant.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);

        builder.HasMany(tenant => tenant.Roles).WithOne().HasForeignKey(role => role.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(tenant => tenant.Roles).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class TenantMemberConfiguration : IEntityTypeConfiguration<TenantMember>
{
    public void Configure(EntityTypeBuilder<TenantMember> builder)
    {
        builder.ToTable("tenant_members", table => table.HasCheckConstraint(
            "ck_tenant_members_site_limit", "site_limited OR cardinality(site_ids) = 0"));
        builder.Property(member => member.SiteLimited).HasColumnName("site_limited").HasDefaultValue(false);
        builder.Property(member => member.SiteIds).HasColumnName("site_ids").HasDefaultValueSql("'{}'");
        builder.HasKey(member => new { member.TenantId, member.UserId });
        builder.Property(member => member.TenantId).HasColumnName("tenant_id").HasMaxLength(Tenant.IdMaxLength);
        builder.Property(member => member.UserId).HasColumnName("user_id");
        builder.Property(member => member.RoleId).HasColumnName("role_id");
        builder.Property(member => member.CreatedAt).HasColumnName("created_at");

        // The model never deletes a tenant (the deletion of slice 60 removes the memberships itself); a removed user takes their memberships along.
        builder.HasOne<Tenant>().WithMany().HasForeignKey(member => member.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentityUser<Guid>>().WithMany().HasForeignKey(member => member.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(member => member.UserId).HasDatabaseName("ix_tenant_members_user_id");

        // The role must belong to the member's own tenant: the foreign key is (tenant_id, role_id) to the role's (tenant_id, id).
        builder.HasOne<TenantRole>().WithMany()
            .HasForeignKey(member => new { member.TenantId, member.RoleId })
            .HasPrincipalKey(role => new { role.TenantId, role.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(member => new { member.TenantId, member.RoleId }).HasDatabaseName("ix_tenant_members_tenant_id_role_id");
    }
}
