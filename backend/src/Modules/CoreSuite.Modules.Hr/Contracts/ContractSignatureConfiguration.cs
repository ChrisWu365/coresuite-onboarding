using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Contracts;

internal sealed class ContractSignatureConfiguration : IEntityTypeConfiguration<ContractSignature>
{
    public void Configure(EntityTypeBuilder<ContractSignature> builder)
    {
        builder.ToTable("contract_signatures", table =>
        {
            // No signature is stored without the candidate's consent (AC-14.5).
            table.HasCheckConstraint("ck_contract_signatures_consent_given", "consent_given");
        });
        builder.HasKey(signature => signature.Id);
        builder.IsTenantOwned();
        builder.Property(signature => signature.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(signature => signature.ContractId).HasColumnName("contract_id");
        builder.Property(signature => signature.CandidateId).HasColumnName("candidate_id");
        builder.Property(signature => signature.SignedDocumentId).HasColumnName("signed_document_id");
        builder.Property(signature => signature.SignedAt).HasColumnName("signed_at");
        builder.Property(signature => signature.IpAddress).HasColumnName("ip_address").HasMaxLength(ContractSignature.IpAddressMaxLength);
        builder.Property(signature => signature.UserAgent).HasColumnName("user_agent").HasMaxLength(ContractSignature.UserAgentMaxLength);
        builder.Property(signature => signature.ConsentGiven).HasColumnName("consent_given");
        builder.Property(signature => signature.Method).HasColumnName("method").HasConversion<string>().HasMaxLength(10);
        builder.Property(signature => signature.TypedName).HasColumnName("typed_name").HasMaxLength(ContractSignature.TypedNameMaxLength);
        builder.Property(signature => signature.UnsignedSha256).HasColumnName("unsigned_sha256").HasColumnType("char(64)");
        builder.Property(signature => signature.SignedSha256).HasColumnName("signed_sha256").HasColumnType("char(64)");

        // One signature per contract: the unique index is what makes a concurrent double-sign write one row.
        builder.HasOne<Contract>().WithMany().HasForeignKey(signature => signature.ContractId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(TenantModel.Property, nameof(ContractSignature.ContractId)).IsUnique().HasDatabaseName("ux_contract_signatures_contract_id");
        builder.HasOne<Candidate>().WithMany().HasForeignKey(signature => signature.CandidateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(TenantModel.Property, nameof(ContractSignature.CandidateId)).HasDatabaseName("ix_contract_signatures_candidate_id");
        builder.HasOne<Document>().WithMany().HasForeignKey(signature => signature.SignedDocumentId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(signature => signature.CreatedAt).HasColumnName("created_at");
        builder.Property(signature => signature.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(signature => signature.UpdatedAt).HasColumnName("updated_at");
        builder.Property(signature => signature.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}
