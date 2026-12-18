using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Identity.Security;

internal sealed class AuthenticatorStepConfiguration : IEntityTypeConfiguration<AuthenticatorStep>
{
    public void Configure(EntityTypeBuilder<AuthenticatorStep> builder)
    {
        builder.ToTable("authenticator_steps");
        builder.HasKey(step => step.UserId);
        builder.Property(step => step.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(step => step.LastStep).HasColumnName("last_step");
        builder.HasOne<IdentityUser<Guid>>().WithMany().HasForeignKey(step => step.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
