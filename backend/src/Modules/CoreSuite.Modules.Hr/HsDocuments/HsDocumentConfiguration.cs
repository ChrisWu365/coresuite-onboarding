using System.Text.Json;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.HsDocuments;

internal sealed class HsDocumentConfiguration : IEntityTypeConfiguration<HsDocument>
{
    public void Configure(EntityTypeBuilder<HsDocument> builder)
    {
        builder.ToTable("hs_documents");
        builder.HasKey(document => document.Id);
        builder.IsTenantOwned();
        builder.IsReferencedWithinTenant("hs_documents");
        builder.Property(document => document.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(document => document.Title).HasColumnName("title").HasMaxLength(HsDocument.TitleMaxLength);
        builder.Property(document => document.Description).HasColumnName("description").HasMaxLength(HsDocument.DescriptionMaxLength);
        builder.Property(document => document.IsMandatory).HasColumnName("is_mandatory");
        builder.Property(document => document.IsActive).HasColumnName("is_active");
        builder.Property(document => document.CurrentVersion).HasColumnName("current_version");
        builder.Property(document => document.CurrentDocumentId).HasColumnName("current_document_id");

        builder.HasOne<Document>().WithMany().HasForeignKey(document => document.CurrentDocumentId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(document => document.CreatedAt).HasColumnName("created_at");
        builder.Property(document => document.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(document => document.UpdatedAt).HasColumnName("updated_at");
        builder.Property(document => document.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}

internal sealed class HsDocumentVersionConfiguration : IEntityTypeConfiguration<HsDocumentVersion>
{
    private static readonly JsonSerializerOptions QuizJson = new(JsonSerializerDefaults.Web);

    public const string UniqueVersionIndex = "ux_hs_document_versions_hs_document_id_version";

    public void Configure(EntityTypeBuilder<HsDocumentVersion> builder)
    {
        builder.ToTable("hs_document_versions");
        builder.HasKey(version => version.Id);
        builder.IsTenantOwned();
        builder.IsReferencedWithinTenant("hs_document_versions");
        builder.Property(version => version.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(version => version.HsDocumentId).HasColumnName("hs_document_id");
        builder.Property(version => version.Version).HasColumnName("version");
        builder.Property(version => version.DocumentId).HasColumnName("document_id");
        builder.Property(version => version.PublishedAt).HasColumnName("published_at");
        builder.Property(version => version.SourceFormat).HasColumnName("source_format").HasConversion<string>().HasMaxLength(10).HasDefaultValue(HsSourceFormat.Pdf);
        // The questions as a JSON array; NULL means no quiz. Rows are insert-only, so reference equality is enough.
        builder.Property(version => version.Quiz).HasColumnName("quiz_questions").HasColumnType("jsonb")
            .HasConversion(
                quiz => JsonSerializer.Serialize(quiz!.Questions, QuizJson),
                json => HsQuiz.Restore(JsonSerializer.Deserialize<List<HsQuizQuestion>>(json, QuizJson)!));

        builder.HasOne<HsDocument>().WithMany().HasForeignKey(version => version.HsDocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany().HasForeignKey(version => version.DocumentId).OnDelete(DeleteBehavior.Restrict);
        // Two publishes can never leave the same version number behind, whatever else writes the table (AC-05.4).
        builder.HasIndex(version => new { version.HsDocumentId, version.Version }).IsUnique().HasDatabaseName(UniqueVersionIndex);
    }
}
