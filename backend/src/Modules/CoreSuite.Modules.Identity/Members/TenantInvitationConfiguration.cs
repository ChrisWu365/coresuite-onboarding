using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Identity.Members;

internal sealed class TenantInvitationConfiguration : IEntityTypeConfiguration<TenantInvitation>
{
    public void Configure(EntityTypeBuilder<TenantInvitation> builder)
    {
        builder.ToTable("tenant_invitations", table =>
        {
            table.HasCheckConstraint("ck_tenant_invitations_pending_role", "status <> 'Pending' OR role_id IS NOT NULL");
            table.HasCheckConstraint("ck_tenant_invitations_site_limit", "site_limited OR cardinality(site_ids) = 0");
        });
        builder.Property(invitation => invitation.SiteLimited).HasColumnName("site_limited").HasDefaultValue(false);
        builder.Property(invitation => invitation.SiteIds).HasColumnName("site_ids").HasDefaultValueSql("'{}'");
        builder.HasKey(invitation => invitation.Id);
        builder.Property(invitation => invitation.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(invitation => invitation.TenantId).HasColumnName("tenant_id").HasMaxLength(Tenant.IdMaxLength);
        builder.Property(invitation => invitation.Email).HasColumnName("email").HasMaxLength(TenantInvitation.EmailMaxLength);
        builder.Property(invitation => invitation.NormalizedEmail).HasColumnName("normalized_email").HasMaxLength(TenantInvitation.EmailMaxLength);
        builder.Property(invitation => invitation.RoleId).HasColumnName("role_id");
        builder.Property(invitation => invitation.TokenHash).HasColumnName("token_hash").HasMaxLength(TenantInvitation.TokenHashLength);
        builder.Property(invitation => invitation.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(invitation => invitation.ExpiresAt).HasColumnName("expires_at");
        builder.Property(invitation => invitation.InvitedBy).HasColumnName("invited_by");
        builder.Property(invitation => invitation.ByPlatform).HasColumnName("by_platform").HasDefaultValue(false);

        builder.Property(invitation => invitation.CreatedAt).HasColumnName("created_at");
        builder.Property(invitation => invitation.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(invitation => invitation.UpdatedAt).HasColumnName("updated_at");
        builder.Property(invitation => invitation.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);

        // invited_by has no foreign key: like audit_logs.user_id it is a history fact that must outlive the user.
        builder.HasOne<Tenant>().WithMany().HasForeignKey(invitation => invitation.TenantId).OnDelete(DeleteBehavior.Restrict);
        // The role must belong to the invitation's own tenant: the foreign key is (tenant_id, role_id) to the role's (tenant_id, id).
        builder.HasOne<TenantRole>().WithMany()
            .HasForeignKey(invitation => new { invitation.TenantId, invitation.RoleId })
            .HasPrincipalKey(role => new { role.TenantId, role.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // The token is looked up alone, so its hash is unique across the installation.
        builder.HasIndex(invitation => invitation.TokenHash).IsUnique().HasDatabaseName("ux_tenant_invitations_token_hash");
        builder.HasIndex(invitation => new { invitation.TenantId, invitation.NormalizedEmail })
            .IsUnique().HasFilter("status = 'Pending'").HasDatabaseName(TenantInvitation.OpenInvitationIndex);
        builder.HasIndex(invitation => invitation.TenantId)
            .IsUnique().HasFilter("status = 'Pending' AND by_platform").HasDatabaseName(TenantInvitation.PlatformInvitationIndex);
        builder.HasIndex(invitation => new { invitation.TenantId, invitation.RoleId }).HasDatabaseName("ix_tenant_invitations_tenant_id_role_id");
    }
}
