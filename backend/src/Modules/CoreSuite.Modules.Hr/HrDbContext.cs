using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Hr.Sites;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr;

/// <summary>HR module tables, all in the <c>hr</c> schema with their own migrations history table.</summary>
public sealed class HrDbContext(DbContextOptions<HrDbContext> options) : DbContext(options)
{
    public const string Schema = "hr";

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Candidate> Candidates => Set<Candidate>();

    public DbSet<CandidateHsVersion> CandidateHsVersions => Set<CandidateHsVersion>();

    public DbSet<Contract> Contracts => Set<Contract>();

    public DbSet<ContractSignature> ContractSignatures => Set<ContractSignature>();

    public DbSet<ContractTemplate> ContractTemplates => Set<ContractTemplate>();

    public DbSet<ContractTemplateVersion> ContractTemplateVersions => Set<ContractTemplateVersion>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();

    public DbSet<EmailOutboxItem> EmailOutbox => Set<EmailOutboxItem>();

    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<EmployeeSite> EmployeeSites => Set<EmployeeSite>();

    public DbSet<HsAcknowledgement> HsAcknowledgements => Set<HsAcknowledgement>();

    public DbSet<HsDocument> HsDocuments => Set<HsDocument>();

    public DbSet<HsDocumentVersion> HsDocumentVersions => Set<HsDocumentVersion>();

    public DbSet<HsInduction> HsInductions => Set<HsInduction>();

    public DbSet<HsLink> HsLinks => Set<HsLink>();

    public DbSet<Site> Sites => Set<Site>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Listed by hand instead of scanning the assembly, so the set of mapped tables is visible in one place.
        // A new entity must be added here.
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());
        modelBuilder.ApplyConfiguration(new CandidateConfiguration());
        modelBuilder.ApplyConfiguration(new CandidateHsVersionConfiguration());
        modelBuilder.ApplyConfiguration(new ContractConfiguration());
        modelBuilder.ApplyConfiguration(new ContractSignatureConfiguration());
        modelBuilder.ApplyConfiguration(new ContractTemplateConfiguration());
        modelBuilder.ApplyConfiguration(new ContractTemplateVersionConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentTypeConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentConfiguration());
        modelBuilder.ApplyConfiguration(new EmailOutboxConfiguration());
        modelBuilder.ApplyConfiguration(new EmailTemplateConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeSiteConfiguration());
        modelBuilder.ApplyConfiguration(new HsAcknowledgementConfiguration());
        modelBuilder.ApplyConfiguration(new HsDocumentConfiguration());
        modelBuilder.ApplyConfiguration(new HsDocumentVersionConfiguration());
        modelBuilder.ApplyConfiguration(new HsInductionConfiguration());
        modelBuilder.ApplyConfiguration(new HsLinkConfiguration());
        modelBuilder.ApplyConfiguration(new SiteConfiguration());
    }
}
