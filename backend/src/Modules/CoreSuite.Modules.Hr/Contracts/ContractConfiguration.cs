using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Contracts;

internal sealed class ContractConfiguration : IEntityTypeConfiguration<Contract>
{
    public void Configure(EntityTypeBuilder<Contract> builder)
    {
        builder.ToTable("contracts", table =>
        {
            // A signed contract always has its signed PDF and its signing time.
            table.HasCheckConstraint(
                "ck_contracts_signed_has_document", "status <> 'Signed' OR (signed_document_id IS NOT NULL AND signed_at IS NOT NULL)");
            // A contract belongs to an employee, to a candidate, or (once the candidate is activated) to both.
            table.HasCheckConstraint("ck_contracts_has_owner", "employee_id IS NOT NULL OR candidate_id IS NOT NULL");
        });
        builder.HasKey(contract => contract.Id);
        builder.IsTenantOwned();
        builder.IsReferencedWithinTenant("contracts");
        builder.Property(contract => contract.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(contract => contract.EmployeeId).HasColumnName("employee_id");
        builder.Property(contract => contract.CandidateId).HasColumnName("candidate_id");
        builder.Property(contract => contract.Title).HasColumnName("title").HasMaxLength(Contract.TitleMaxLength);
        builder.Property(contract => contract.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(contract => contract.UnsignedDocumentId).HasColumnName("unsigned_document_id");
        builder.Property(contract => contract.SignedDocumentId).HasColumnName("signed_document_id");
        builder.Property(contract => contract.SentAt).HasColumnName("sent_at");
        builder.Property(contract => contract.SignedAt).HasColumnName("signed_at");
        builder.Property(contract => contract.ExpiresOn).HasColumnName("expires_on").HasColumnType("date");

        builder.HasOne<Employee>().WithMany().HasForeignKey(contract => contract.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Candidate>().WithMany().HasForeignKey(contract => contract.CandidateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(TenantModel.Property, nameof(Contract.CandidateId)).HasDatabaseName("ix_contracts_candidate_id");
        builder.HasOne<Document>().WithMany().HasForeignKey(contract => contract.UnsignedDocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany().HasForeignKey(contract => contract.SignedDocumentId).OnDelete(DeleteBehavior.Restrict);
        // The list of one employee, newest first.
        builder.HasIndex(contract => new { contract.EmployeeId, contract.CreatedAt })
            .IsDescending(false, true).HasDatabaseName("ix_contracts_employee_id_created_at");

        builder.Property(contract => contract.CreatedAt).HasColumnName("created_at");
        builder.Property(contract => contract.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(contract => contract.UpdatedAt).HasColumnName("updated_at");
        builder.Property(contract => contract.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}
