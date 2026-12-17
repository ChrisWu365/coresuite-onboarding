using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.ContractTemplates;

internal sealed class ContractTemplateConfiguration : IEntityTypeConfiguration<ContractTemplate>
{
    /// <summary>
    /// Unique index on <c>lower(title)</c>. EF Core cannot model an expression index, so the migration creates it
    /// with raw SQL and this name is how a violation is recognised when saving.
    /// </summary>
    public const string UniqueTitleIndex = "ix_contract_templates_title_lower";

    public void Configure(EntityTypeBuilder<ContractTemplate> builder)
    {
        builder.ToTable("contract_templates");
        builder.HasKey(template => template.Id);
        builder.IsTenantOwned();
        builder.IsReferencedWithinTenant("contract_templates");
        builder.Property(template => template.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(template => template.Title).HasColumnName("title").HasMaxLength(ContractTemplate.TitleMaxLength);
        builder.Property(template => template.IsActive).HasColumnName("is_active");
        builder.Property(template => template.CurrentVersion).HasColumnName("current_version");

        builder.Property(template => template.CreatedAt).HasColumnName("created_at");
        builder.Property(template => template.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(template => template.UpdatedAt).HasColumnName("updated_at");
        builder.Property(template => template.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}

internal sealed class ContractTemplateVersionConfiguration : IEntityTypeConfiguration<ContractTemplateVersion>
{
    public const string UniqueVersionIndex = "ux_contract_template_versions_contract_template_id_version";

    public void Configure(EntityTypeBuilder<ContractTemplateVersion> builder)
    {
        builder.ToTable("contract_template_versions");
        builder.HasKey(version => version.Id);
        builder.IsTenantOwned();
        builder.IsReferencedWithinTenant("contract_template_versions");
        builder.Property(version => version.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(version => version.ContractTemplateId).HasColumnName("contract_template_id");
        builder.Property(version => version.Version).HasColumnName("version");
        builder.Property(version => version.DocumentId).HasColumnName("document_id");
        builder.Property(version => version.PublishedAt).HasColumnName("published_at");
        builder.Property(version => version.PublishedBy).HasColumnName("published_by").HasMaxLength(ContractTemplateVersion.PublishedByMaxLength);

        builder.HasOne<ContractTemplate>().WithMany().HasForeignKey(version => version.ContractTemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany().HasForeignKey(version => version.DocumentId).OnDelete(DeleteBehavior.Restrict);
        // Two publishes can never leave the same version number behind, whatever else writes the table (AC-12.14).
        builder.HasIndex(version => new { version.ContractTemplateId, version.Version }).IsUnique().HasDatabaseName(UniqueVersionIndex);
    }
}
