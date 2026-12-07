using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CoreSuite.Modules.Hr.HsDocuments;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// One H&amp;S document version a candidate is locked to at the invite (the current version of every active mandatory
/// document then). Rows are only ever added; a later version of the document never changes them.
/// </summary>
public sealed class CandidateHsVersion
{
    // Used by EF Core when it materializes a row.
    private CandidateHsVersion()
    {
    }

    public CandidateHsVersion(Guid candidateId, Guid hsDocumentVersionId)
    {
        CandidateId = candidateId;
        HsDocumentVersionId = hsDocumentVersionId;
    }

    public Guid CandidateId { get; private set; }

    public Guid HsDocumentVersionId { get; private set; }
}

internal sealed class CandidateHsVersionConfiguration : IEntityTypeConfiguration<CandidateHsVersion>
{
    public void Configure(EntityTypeBuilder<CandidateHsVersion> builder)
    {
        builder.ToTable("candidate_hs_versions");
        builder.HasKey(row => new { row.CandidateId, row.HsDocumentVersionId });
        builder.Property(row => row.CandidateId).HasColumnName("candidate_id");
        builder.Property(row => row.HsDocumentVersionId).HasColumnName("hs_document_version_id");
        builder.HasOne<Candidate>().WithMany().HasForeignKey(row => row.CandidateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HsDocumentVersion>().WithMany().HasForeignKey(row => row.HsDocumentVersionId).OnDelete(DeleteBehavior.Restrict);
    }
}
