using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Auditing;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public const string Table = "audit_logs";

    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable(Table);
        builder.HasKey(log => log.Id);
        builder.IsTenantOwned();
        builder.Property(log => log.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(log => log.EntityType).HasColumnName("entity_type").HasMaxLength(50);
        builder.Property(log => log.EntityId).HasColumnName("entity_id");
        builder.Property(log => log.Action).HasColumnName("action").HasMaxLength(50);
        builder.Property(log => log.FromStatus).HasColumnName("from_status").HasMaxLength(30);
        builder.Property(log => log.ToStatus).HasColumnName("to_status").HasMaxLength(30);
        // Two columns for one text (slice 63): reason for fixed texts, reason_encrypted for what says something about a person.
        builder.Ignore(log => log.Reason);
        builder.Property(log => log.FixedReason).HasColumnName("reason").HasMaxLength(1000);
        foreach (var field in AuditLog.ProtectedFields)
        {
            builder.Property<string>(field.ShadowProperty).HasColumnName(field.Column).HasColumnType("text").IsRequired(field.Required);
        }

        builder.Property(log => log.Actor).HasColumnName("actor").HasMaxLength(100);
        builder.Property(log => log.OccurredAt).HasColumnName("occurred_at");
        // History is always read per entity.
        builder.HasIndex(log => new { log.EntityType, log.EntityId }).HasDatabaseName("ix_audit_logs_entity");
        // The dashboard reads the newest rows across all entities.
        builder.HasIndex(log => new { log.OccurredAt, log.Id }).HasDatabaseName("ix_audit_logs_occurred_at").IsDescending(true, true);
    }
}
