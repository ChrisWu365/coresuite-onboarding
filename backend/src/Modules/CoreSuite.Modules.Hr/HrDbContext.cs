using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.DataDeletion;
using CoreSuite.Modules.Hr.DataExports;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Hr.SensitiveViews;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.Modules.Hr.Tenancy;
using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.EntityFrameworkCore;
using Finbuckle.MultiTenant.EntityFrameworkCore.Extensions;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr;

/// <summary>
/// HR module tables, all in the <c>hr</c> schema with their own migrations history table. Every table except the shared
/// <c>document_types</c> belongs to one tenant: the context binds to the tenant of its scope when it is created, filters
/// every query by it and refuses a row of another tenant (Slice 39). Without a tenant a read throws and an insert fails.
/// </summary>
public sealed class HrDbContext : MultiTenantDbContext
{
    public const string Schema = "hr";

    public HrDbContext(IMultiTenantContextAccessor accessor, DbContextOptions<HrDbContext> options)
        : base(accessor, options)
    {
        // Gives a tracked entity its TenantId (a shadow property that is part of the composite keys) when it is attached.
        this.EnforceMultiTenantOnTracking();
    }

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Candidate> Candidates => Set<Candidate>();

    public DbSet<CandidateHsVersion> CandidateHsVersions => Set<CandidateHsVersion>();

    public DbSet<Contract> Contracts => Set<Contract>();

    public DbSet<ContractSignature> ContractSignatures => Set<ContractSignature>();

    public DbSet<ContractTemplate> ContractTemplates => Set<ContractTemplate>();

    public DbSet<ContractTemplateVersion> ContractTemplateVersions => Set<ContractTemplateVersion>();

    public DbSet<DataExport> DataExports => Set<DataExport>();

    public DbSet<DeletedFile> DeletedFiles => Set<DeletedFile>();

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

    public DbSet<SensitiveView> SensitiveViews => Set<SensitiveView>();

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
        modelBuilder.ApplyConfiguration(new DataExportConfiguration());
        modelBuilder.ApplyConfiguration(new DeletedFileConfiguration());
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
        modelBuilder.ApplyConfiguration(new SensitiveViewConfiguration());
        modelBuilder.ApplyConfiguration(new SiteConfiguration());
        TenantModel.MakeForeignKeysTenantScoped(modelBuilder.Model);
        // Last: Finbuckle adds the query filter to every table marked multi-tenant above.
        base.OnModelCreating(modelBuilder);
    }
}
