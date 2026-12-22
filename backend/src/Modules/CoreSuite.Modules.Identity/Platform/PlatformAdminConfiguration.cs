using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Identity.Platform;

internal sealed class PlatformAdminConfiguration : IEntityTypeConfiguration<PlatformAdmin>
{
    public void Configure(EntityTypeBuilder<PlatformAdmin> builder)
    {
        builder.ToTable("platform_admins");
        builder.HasKey(admin => admin.UserId);
        builder.Property(admin => admin.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(admin => admin.GrantedAt).HasColumnName("granted_at");

        // A removed account takes its platform right along.
        builder.HasOne<IdentityUser<Guid>>().WithMany().HasForeignKey(admin => admin.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
