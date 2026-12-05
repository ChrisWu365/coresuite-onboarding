using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Npgsql;

namespace CoreSuite.Modules.Hr.Outbox;

internal sealed class EmailOutboxConfiguration : IEntityTypeConfiguration<EmailOutboxItem>
{
    public const string UniquePendingIndex = "ux_email_outbox_pending_kind_employee";

    /// <summary>True when <paramref name="exception"/> is the partial unique index refusing a second pending job of a kind for an employee.</summary>
    public static bool IsPendingConflict(PostgresException exception) =>
        exception is { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: UniquePendingIndex };

    public void Configure(EntityTypeBuilder<EmailOutboxItem> builder)
    {
        builder.ToTable("email_outbox", table =>
            // A sent job always says when.
            table.HasCheckConstraint("ck_email_outbox_sent_has_time", "status <> 'Sent' OR sent_at IS NOT NULL"));
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(item => item.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(40);
        builder.Property(item => item.EmployeeId).HasColumnName("employee_id");
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(item => item.Attempts).HasColumnName("attempts");
        builder.Property(item => item.NextAttemptAt).HasColumnName("next_attempt_at");
        builder.Property(item => item.LastError).HasColumnName("last_error").HasMaxLength(EmailOutboxItem.LastErrorMaxLength);
        builder.Property(item => item.CreatedAt).HasColumnName("created_at");
        builder.Property(item => item.SentAt).HasColumnName("sent_at");

        builder.HasOne<Employee>().WithMany().HasForeignKey(item => item.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        // One pending job of a kind per employee: queuing again before it is sent is a no-op (ON CONFLICT DO NOTHING).
        builder.HasIndex(item => new { item.Kind, item.EmployeeId }).IsUnique().HasDatabaseName(UniquePendingIndex)
            .HasFilter("status = 'Pending'");
        // The sender reads the due Pending jobs; the admin page filters by status.
        builder.HasIndex(item => new { item.Status, item.NextAttemptAt }).HasDatabaseName("ix_email_outbox_status_next_attempt");
    }
}
