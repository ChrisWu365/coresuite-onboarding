using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Identity.Security;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");
        builder.HasKey(log => log.Id);
        builder.Property(log => log.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(log => log.UserId).HasColumnName("user_id");
        builder.Property(log => log.Action).HasColumnName("action").HasConversion<string>().HasMaxLength(30);
        builder.Property(log => log.OccurredAt).HasColumnName("occurred_at");
        builder.Property(log => log.TenantId).HasColumnName("tenant_id").HasMaxLength(Tenants.Tenant.IdMaxLength);
        builder.Property(log => log.SubjectId).HasColumnName("subject_id");
        builder.Property(log => log.Note).HasColumnName("note").HasMaxLength(AuditLog.NoteMaxLength);
        builder.HasIndex(log => new { log.UserId, log.OccurredAt }).HasDatabaseName("ix_audit_logs_user_id_occurred_at");
    }
}
