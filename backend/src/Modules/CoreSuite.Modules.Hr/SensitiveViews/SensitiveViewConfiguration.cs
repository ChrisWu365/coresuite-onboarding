using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.SensitiveViews;

internal sealed class SensitiveViewConfiguration : IEntityTypeConfiguration<SensitiveView>
{
    public void Configure(EntityTypeBuilder<SensitiveView> builder)
    {
        builder.ToTable("sensitive_views", table =>
        {
            // A view belongs to exactly one record, and always names a group.
            table.HasCheckConstraint("ck_sensitive_views_one_subject", "(employee_id IS NULL) <> (candidate_id IS NULL)");
            table.HasCheckConstraint("ck_sensitive_views_one_group", "personal OR health OR pay");
        });
        builder.HasKey(view => view.Id);
        builder.IsTenantOwned();
        builder.Property(view => view.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(view => view.ViewerId).HasColumnName("viewer_id");
        builder.Property(view => view.ViewerEmail).HasColumnName("viewer_email").HasMaxLength(SensitiveView.ViewerEmailMaxLength);
        builder.Property(view => view.CandidateId).HasColumnName("candidate_id");
        builder.Property(view => view.EmployeeId).HasColumnName("employee_id");
        builder.Property(view => view.Personal).HasColumnName("personal");
        builder.Property(view => view.Health).HasColumnName("health");
        builder.Property(view => view.Pay).HasColumnName("pay");
        builder.Property(view => view.Item).HasColumnName("item").HasMaxLength(SensitiveView.ItemMaxLength);
        builder.Property(view => view.Purpose).HasColumnName("purpose").HasConversion<string>().HasMaxLength(20);
        builder.Property(view => view.ViewedAt).HasColumnName("viewed_at");

        builder.HasOne<Candidate>().WithMany().HasForeignKey(view => view.CandidateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(view => view.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        // The log is read per record, newest first, a page at a time.
        builder.HasIndex(TenantModel.Property, nameof(SensitiveView.CandidateId), nameof(SensitiveView.ViewedAt), nameof(SensitiveView.Id))
            .IsDescending(false, false, true, true).HasDatabaseName("ix_sensitive_views_candidate").HasFilter("candidate_id IS NOT NULL");
        builder.HasIndex(TenantModel.Property, nameof(SensitiveView.EmployeeId), nameof(SensitiveView.ViewedAt), nameof(SensitiveView.Id))
            .IsDescending(false, false, true, true).HasDatabaseName("ix_sensitive_views_employee").HasFilter("employee_id IS NOT NULL");
    }
}
