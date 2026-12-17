using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Auditing;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");
        builder.HasKey(log => log.Id);
        builder.IsTenantOwned();
        builder.Property(log => log.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(log => log.EntityType).HasColumnName("entity_type").HasMaxLength(50);
        builder.Property(log => log.EntityId).HasColumnName("entity_id");
        builder.Property(log => log.Action).HasColumnName("action").HasMaxLength(50);
        builder.Property(log => log.FromStatus).HasColumnName("from_status").HasMaxLength(30);
        builder.Property(log => log.ToStatus).HasColumnName("to_status").HasMaxLength(30);
        builder.Property(log => log.Reason).HasColumnName("reason").HasMaxLength(1000);
        builder.Property(log => log.Actor).HasColumnName("actor").HasMaxLength(100);
        builder.Property(log => log.OccurredAt).HasColumnName("occurred_at");
        // History is always read per entity.
        builder.HasIndex(log => new { log.EntityType, log.EntityId }).HasDatabaseName("ix_audit_logs_entity");
        // The dashboard reads the newest rows across all entities.
        builder.HasIndex(log => new { log.OccurredAt, log.Id }).HasDatabaseName("ix_audit_logs_occurred_at").IsDescending(true, true);
    }
}
