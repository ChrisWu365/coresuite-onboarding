using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.DataExports;

internal sealed class DataExportConfiguration : IEntityTypeConfiguration<DataExport>
{
    public void Configure(EntityTypeBuilder<DataExport> builder)
    {
        builder.ToTable("data_exports");
        builder.HasKey(export => export.Id);
        builder.IsTenantOwned();
        builder.Property(export => export.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(export => export.RequestedBy).HasColumnName("requested_by");
        builder.Property(export => export.RequestedByEmail).HasColumnName("requested_by_email").HasMaxLength(DataExport.RequestedByEmailMaxLength);
        builder.Property(export => export.RequestedAt).HasColumnName("requested_at");
        builder.Property(export => export.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(export => export.StartedAt).HasColumnName("started_at");
        builder.Property(export => export.EndedAt).HasColumnName("ended_at");
        builder.Property(export => export.FileCount).HasColumnName("file_count");
        builder.Property(export => export.MissingFileCount).HasColumnName("missing_file_count");
        builder.Property(export => export.SizeBytes).HasColumnName("size_bytes");

        // The list is read newest first.
        builder.HasIndex(TenantModel.Property, nameof(DataExport.RequestedAt), nameof(DataExport.Id))
            .IsDescending(false, true, true).HasDatabaseName("ix_data_exports_requested_at");
    }
}
