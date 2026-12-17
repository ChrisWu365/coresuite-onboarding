using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.HsDocuments;

internal sealed class HsLinkConfiguration : IEntityTypeConfiguration<HsLink>
{
    public void Configure(EntityTypeBuilder<HsLink> builder)
    {
        builder.ToTable("hs_links");
        builder.HasKey(link => link.EmployeeId);
        builder.IsTenantOwned();
        builder.Property(link => link.EmployeeId).HasColumnName("employee_id").ValueGeneratedNever();
        builder.Property(link => link.TokenHash).HasColumnName("token_hash").HasMaxLength(CandidateToken.HashLength).IsFixedLength();
        builder.Property(link => link.ExpiresAt).HasColumnName("expires_at");
        builder.Property(link => link.CreatedAt).HasColumnName("created_at");

        builder.HasOne<Employee>().WithOne().HasForeignKey<HsLink>(link => link.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        // The public endpoint finds the row by the hash of the token in the link.
        builder.HasIndex(link => link.TokenHash).IsUnique().HasDatabaseName("ux_hs_links_token_hash");
    }
}
