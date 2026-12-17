using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.EmailTemplates;

internal sealed class EmailTemplateConfiguration : IEntityTypeConfiguration<EmailTemplate>
{
    public void Configure(EntityTypeBuilder<EmailTemplate> builder)
    {
        builder.ToTable("email_templates");
        builder.HasKey(template => template.Id);
        builder.IsTenantOwned();
        builder.Property(template => template.Id).HasColumnName("id").ValueGeneratedNever();
        // The enum is stored by name, so a reader of the table sees which email a row is.
        builder.Property(template => template.Key).HasColumnName("key").HasMaxLength(40).HasConversion<string>();
        // One template per key and tenant.
        builder.HasIndex(TenantModel.Property, nameof(EmailTemplate.Key)).IsUnique().HasDatabaseName("ux_email_templates_key");
        builder.Property(template => template.Subject).HasColumnName("subject").HasMaxLength(EmailTemplate.SubjectMaxLength);
        builder.Property(template => template.Body).HasColumnName("body").HasMaxLength(EmailTemplate.BodyMaxLength);
        builder.Property(template => template.EditedAt).HasColumnName("edited_at");
        builder.Property(template => template.EditedByEmail).HasColumnName("edited_by_email").HasMaxLength(EmailTemplate.EditorEmailMaxLength);
        // First use of the xmin token (docs/rules/01-backend-dotnet.md section 5): a long-lived edit form must not lose an update.
        builder.Property(template => template.Version).HasColumnName("xmin").HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.Property(template => template.CreatedAt).HasColumnName("created_at");
        builder.Property(template => template.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(template => template.UpdatedAt).HasColumnName("updated_at");
        builder.Property(template => template.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}
