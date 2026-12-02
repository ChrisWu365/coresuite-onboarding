using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Sites;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr;

/// <summary>HR module tables, all in the <c>hr</c> schema with their own migrations history table.</summary>
public sealed class HrDbContext(DbContextOptions<HrDbContext> options) : DbContext(options)
{
    public const string Schema = "hr";

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();

    public DbSet<Site> Sites => Set<Site>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HrDbContext).Assembly);
    }
}
