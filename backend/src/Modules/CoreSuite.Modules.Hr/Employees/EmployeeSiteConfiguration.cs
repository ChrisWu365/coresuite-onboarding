using CoreSuite.Modules.Hr.Sites;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Employees;

internal sealed class EmployeeSiteConfiguration : IEntityTypeConfiguration<EmployeeSite>
{
    /// <summary>At most one active assignment per employee and site; its violation is how a racing duplicate is recognised.</summary>
    public const string UniqueActiveIndex = "ux_employee_sites_active";

    public void Configure(EntityTypeBuilder<EmployeeSite> builder)
    {
        builder.ToTable("employee_sites", table =>
        {
            // Closed rows carry an end date; an open row may carry a scheduled future one. An assignment cannot end before it starts.
            table.HasCheckConstraint("ck_employee_sites_active_matches_end", "is_active OR end_date IS NOT NULL");
            table.HasCheckConstraint("ck_employee_sites_end_after_start", "end_date IS NULL OR end_date >= start_date");
        });
        builder.HasKey(row => row.Id);
        builder.IsTenantOwned();
        builder.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(row => row.EmployeeId).HasColumnName("employee_id");
        builder.Property(row => row.SiteId).HasColumnName("site_id");
        builder.Property(row => row.RoleAtSite).HasColumnName("role_at_site").HasMaxLength(EmployeeSite.RoleMaxLength);
        builder.Property(row => row.StartDate).HasColumnName("start_date").HasColumnType("date");
        builder.Property(row => row.EndDate).HasColumnName("end_date").HasColumnType("date");
        builder.Property(row => row.IsActive).HasColumnName("is_active");

        builder.HasOne<Employee>().WithMany().HasForeignKey(row => row.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Site>().WithMany().HasForeignKey(row => row.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(row => new { row.EmployeeId, row.SiteId })
            .IsUnique().HasFilter("is_active").HasDatabaseName(UniqueActiveIndex);
        builder.HasIndex(TenantModel.Property, nameof(EmployeeSite.SiteId)).HasDatabaseName("ix_employee_sites_site_id");

        builder.Property(row => row.CreatedAt).HasColumnName("created_at");
        builder.Property(row => row.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(row => row.UpdatedAt).HasColumnName("updated_at");
        builder.Property(row => row.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}
