using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// The evidence of a candidate's signed H&amp;S declaration (Slice 16): when, from where, how, and the hash of the
/// acknowledgement PDF. One row per candidate; immutable: it is inserted once and never updated or deleted.
/// </summary>
public sealed class HsInduction : AuditableEntity
{
    public const int SignedAtNzMaxLength = 50;

    // Used by EF Core when it materializes a row.
    private HsInduction()
    {
    }

    public Guid Id { get; private set; }

    public Guid CandidateId { get; private set; }

    /// <summary>The acknowledgement PDF (document type <c>HsAcknowledgement</c>).</summary>
    public Guid DocumentId { get; private set; }

    /// <summary>UTC.</summary>
    public DateTimeOffset SignedAt { get; private set; }

    /// <summary>The same moment in New Zealand time as printed on the PDF, e.g. <c>8 December 2026 14:05 NZDT</c>.</summary>
    public string SignedAtNz { get; private set; } = string.Empty;

    public string IpAddress { get; private set; } = string.Empty;

    /// <summary>Truncated to <see cref="ContractSignature.UserAgentMaxLength"/>.</summary>
    public string UserAgent { get; private set; } = string.Empty;

    public SignatureMethod Method { get; private set; }

    public string? TypedName { get; private set; }

    /// <summary>Lowercase hex SHA-256 of the acknowledgement PDF.</summary>
    public string PdfSha256 { get; private set; } = string.Empty;

    public static HsInduction Create(
        Guid candidateId,
        Guid documentId,
        DateTimeOffset signedAt,
        string ipAddress,
        string userAgent,
        SignatureMethod method,
        string? typedName,
        string pdfSha256) => new()
        {
            Id = Guid.CreateVersion7(),
            CandidateId = candidateId,
            DocumentId = documentId,
            SignedAt = signedAt.ToUniversalTime(),
            SignedAtNz = WorkCalendar.FormatNz(signedAt),
            IpAddress = ipAddress.Length > ContractSignature.IpAddressMaxLength ? ipAddress[..ContractSignature.IpAddressMaxLength] : ipAddress,
            UserAgent = userAgent.Length > ContractSignature.UserAgentMaxLength ? userAgent[..ContractSignature.UserAgentMaxLength] : userAgent,
            Method = method,
            TypedName = typedName,
            PdfSha256 = pdfSha256,
        };
}

internal sealed class HsInductionConfiguration : IEntityTypeConfiguration<HsInduction>
{
    public void Configure(EntityTypeBuilder<HsInduction> builder)
    {
        builder.ToTable("hs_inductions");
        builder.HasKey(induction => induction.Id);
        builder.IsTenantOwned();
        builder.Property(induction => induction.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(induction => induction.CandidateId).HasColumnName("candidate_id");
        builder.Property(induction => induction.DocumentId).HasColumnName("document_id");
        builder.Property(induction => induction.SignedAt).HasColumnName("signed_at");
        builder.Property(induction => induction.SignedAtNz).HasColumnName("signed_at_nz").HasMaxLength(HsInduction.SignedAtNzMaxLength);
        builder.Property(induction => induction.IpAddress).HasColumnName("ip_address").HasMaxLength(ContractSignature.IpAddressMaxLength);
        builder.Property(induction => induction.UserAgent).HasColumnName("user_agent").HasMaxLength(ContractSignature.UserAgentMaxLength);
        builder.Property(induction => induction.Method).HasColumnName("method").HasConversion<string>().HasMaxLength(10);
        builder.Property(induction => induction.TypedName).HasColumnName("typed_name").HasMaxLength(ContractSignature.TypedNameMaxLength);
        builder.Property(induction => induction.PdfSha256).HasColumnName("pdf_sha256").HasColumnType("char(64)");

        // One induction per candidate: the unique index is what makes a concurrent double-sign write one row.
        builder.HasOne<Candidate>().WithMany().HasForeignKey(induction => induction.CandidateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(TenantModel.Property, nameof(HsInduction.CandidateId)).IsUnique().HasDatabaseName("ux_hs_inductions_candidate_id");
        builder.HasOne<Document>().WithMany().HasForeignKey(induction => induction.DocumentId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(induction => induction.CreatedAt).HasColumnName("created_at");
        builder.Property(induction => induction.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(induction => induction.UpdatedAt).HasColumnName("updated_at");
        builder.Property(induction => induction.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}
