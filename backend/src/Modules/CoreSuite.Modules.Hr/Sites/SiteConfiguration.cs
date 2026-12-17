using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Sites;

internal sealed class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    /// <summary>
    /// Unique index on <c>lower(name)</c>. EF Core cannot model an expression index, so the migration creates it
    /// with raw SQL and this name is how a violation is recognised when saving.
    /// </summary>
    public const string UniqueNameIndex = "ix_sites_name_lower";

    public void Configure(EntityTypeBuilder<Site> builder)
    {
        builder.ToTable("sites");
        builder.HasKey(site => site.Id);
        builder.IsTenantOwned();
        builder.IsReferencedWithinTenant("sites");
        // Ids are created by the entity, never by the database.
        builder.Property(site => site.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(site => site.Name).HasColumnName("name").HasMaxLength(Site.NameMaxLength);
        builder.Property(site => site.Address).HasColumnName("address").HasMaxLength(Site.AddressMaxLength);
        builder.Property(site => site.IsActive).HasColumnName("is_active").HasDefaultValue(true);

        builder.Property(site => site.CreatedAt).HasColumnName("created_at");
        builder.Property(site => site.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(site => site.UpdatedAt).HasColumnName("updated_at");
        builder.Property(site => site.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}
