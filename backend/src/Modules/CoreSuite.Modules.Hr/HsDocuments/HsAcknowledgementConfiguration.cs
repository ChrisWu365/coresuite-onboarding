using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Npgsql;

namespace CoreSuite.Modules.Hr.HsDocuments;

internal sealed class HsAcknowledgementConfiguration : IEntityTypeConfiguration<HsAcknowledgement>
{
    public const string UniqueRowIndex = "ux_hs_acknowledgements_employee_document_version";

    /// <summary>True when <paramref name="exception"/> is the unique index refusing a second row for the same employee, document and version.</summary>
    /// <remarks>Rows are written with set-based SQL, so the violation arrives as a bare <see cref="PostgresException"/>.</remarks>
    public static bool IsDuplicateRow(PostgresException exception) =>
        exception is { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: UniqueRowIndex };

    public void Configure(EntityTypeBuilder<HsAcknowledgement> builder)
    {
        builder.ToTable("hs_acknowledgements", table =>
            // An acknowledged row always says when.
            table.HasCheckConstraint("ck_hs_acknowledgements_acknowledged_has_time", "status <> 'Acknowledged' OR acknowledged_at IS NOT NULL"));
        builder.HasKey(row => row.Id);
        builder.IsTenantOwned();
        builder.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(row => row.EmployeeId).HasColumnName("employee_id");
        builder.Property(row => row.HsDocumentId).HasColumnName("hs_document_id");
        builder.Property(row => row.DocumentVersion).HasColumnName("document_version");
        builder.Property(row => row.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(row => row.AssignedAt).HasColumnName("assigned_at");
        builder.Property(row => row.AcknowledgedAt).HasColumnName("acknowledged_at");
        builder.Property(row => row.AcknowledgedByUserId).HasColumnName("acknowledged_by_user_id");

        builder.HasOne<Employee>().WithMany().HasForeignKey(row => row.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HsDocument>().WithMany().HasForeignKey(row => row.HsDocumentId).OnDelete(DeleteBehavior.Restrict);
        // AC-05.7: one row per employee, document and version, whatever else writes the table.
        builder.HasIndex(row => new { row.EmployeeId, row.HsDocumentId, row.DocumentVersion }).IsUnique().HasDatabaseName(UniqueRowIndex);
        // Counts and retargeting read the rows of one document.
        builder.HasIndex(row => new { row.HsDocumentId, row.DocumentVersion, row.Status }).HasDatabaseName("ix_hs_acknowledgements_document_version_status");
    }
}
