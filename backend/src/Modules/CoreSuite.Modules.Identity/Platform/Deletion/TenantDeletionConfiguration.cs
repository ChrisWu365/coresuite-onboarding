using System.Text.Json;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

internal sealed class TenantDeletionConfiguration : IEntityTypeConfiguration<TenantDeletion>
{
    public const string ScheduledIndex = "ux_tenant_deletions_scheduled";

    // A column with a default is left out of an INSERT while it is empty. The application role may insert only id, tenant_id,
    // reason and requested_by, so every other column has one.
    private const string Nothing = "NULL";

    public void Configure(EntityTypeBuilder<TenantDeletion> builder)
    {
        builder.ToTable("tenant_deletions");
        builder.HasKey(deletion => deletion.Id);
        builder.Ignore(deletion => deletion.DueAt);
        builder.Ignore(deletion => deletion.ShownDueAt);
        builder.Property(deletion => deletion.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(deletion => deletion.TenantId).HasColumnName("tenant_id").HasMaxLength(Tenant.IdMaxLength);
        builder.Property(deletion => deletion.Reason).HasColumnName("reason").HasConversion<string>().HasMaxLength(30);
        builder.Property(deletion => deletion.RequestedBy).HasColumnName("requested_by");
        builder.Property(deletion => deletion.RequestedAt).HasColumnName("requested_at").HasDefaultValueSql("now()");
        builder.Property(deletion => deletion.HeldAt).HasColumnName("held_at").HasDefaultValueSql(Nothing);
        builder.Property(deletion => deletion.RemindedAt).HasColumnName("reminded_at").HasDefaultValueSql(Nothing);
        builder.Property(deletion => deletion.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(TenantDeletionStatus.Scheduled);
        builder.Property(deletion => deletion.CancelledAt).HasColumnName("cancelled_at").HasDefaultValueSql(Nothing);
        builder.Property(deletion => deletion.CancelledBy).HasColumnName("cancelled_by").HasDefaultValueSql(Nothing);
        builder.Property(deletion => deletion.RowsDeletedAt).HasColumnName("rows_deleted_at").HasDefaultValueSql(Nothing);
        builder.Property(deletion => deletion.RowCounts).HasColumnName("row_counts").HasColumnType("jsonb")
            .HasConversion(
                counts => JsonSerializer.Serialize(counts, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<Dictionary<string, long>>(json, JsonSerializerOptions.Default)!,
                // Set once and never edited in place: the same instance means unchanged.
                new ValueComparer<IReadOnlyDictionary<string, long>?>(
                    (left, right) => ReferenceEquals(left, right),
                    counts => counts == null ? 0 : counts.Count,
                    counts => counts))
            .HasDefaultValueSql(Nothing);
        builder.Property(deletion => deletion.FileCount).HasColumnName("file_count").HasDefaultValueSql(Nothing);
        builder.Property(deletion => deletion.CompletedAt).HasColumnName("completed_at").HasDefaultValueSql(Nothing);

        // At most one waiting request per company.
        builder.HasIndex(deletion => deletion.TenantId).IsUnique().HasFilter("status = 'Scheduled'").HasDatabaseName(ScheduledIndex);
    }
}
