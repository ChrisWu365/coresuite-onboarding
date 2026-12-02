using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr;

/// <summary>HR module tables, all in the <c>hr</c> schema with their own migrations history table.</summary>
public sealed class HrDbContext(DbContextOptions<HrDbContext> options, IFieldProtector fieldProtector) : DbContext(options)
{
    public const string Schema = "hr";

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Candidate> Candidates => Set<Candidate>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();

    public DbSet<Site> Sites => Set<Site>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Listed by hand instead of scanning the assembly: the candidate configuration needs the protector, and a
        // scan logs a warning for every configuration it cannot construct. A new entity must be added here.
        // EF Core builds the model once per process, which is safe because the protector is a singleton.
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());
        modelBuilder.ApplyConfiguration(new CandidateConfiguration(fieldProtector));
        modelBuilder.ApplyConfiguration(new DocumentTypeConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentConfiguration());
        modelBuilder.ApplyConfiguration(new SiteConfiguration());
    }
}
