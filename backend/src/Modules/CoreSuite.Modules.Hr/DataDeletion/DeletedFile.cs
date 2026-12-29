using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.DataDeletion;

/// <summary>
/// A file of a deleted company that is still to be removed from storage (slice 60): the retry list, empty for a living company.
/// Only the database function <c>hr.delete_due_tenant</c> writes it, because a wrong key here would delete a living company's file.
/// </summary>
public sealed class DeletedFile
{
    // Used by EF Core when it materializes a row.
    private DeletedFile()
    {
    }

    public string StorageKey { get; private set; } = string.Empty;
}

internal sealed class DeletedFileConfiguration : IEntityTypeConfiguration<DeletedFile>
{
    public void Configure(EntityTypeBuilder<DeletedFile> builder)
    {
        builder.ToTable("deleted_files");
        builder.IsTenantOwned();
        builder.HasKey(TenantModel.Property, nameof(DeletedFile.StorageKey));
        builder.Property(file => file.StorageKey).HasColumnName("storage_key").HasMaxLength(300);
    }
}
