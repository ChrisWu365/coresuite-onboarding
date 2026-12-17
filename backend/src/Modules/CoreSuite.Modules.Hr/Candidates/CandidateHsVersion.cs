using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>How a candidate completed one locked H&amp;S version in the induction. Stored by name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HsCompletion>))]
public enum HsCompletion
{
    /// <summary>All quiz answers were correct.</summary>
    QuizPassed,

    /// <summary>The version has no quiz and the candidate confirmed they read it.</summary>
    ReadConfirmed,
}

/// <summary>
/// One H&amp;S document version a candidate is locked to at the invite (the current version of every active mandatory
/// document then). Rows are only ever added; a later version of the document never changes them. The induction
/// (Slice 16) records the quiz attempts and the completion on the row; completed is final.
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

    /// <summary>Quiz answers submitted so far; every attempt counts.</summary>
    public int QuizAttempts { get; private set; }

    /// <summary>When the version was completed (UTC); null until then.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>How the version was completed; null exactly when <see cref="CompletedAt"/> is.</summary>
    public HsCompletion? Completion { get; private set; }

    public bool IsCompleted => CompletedAt is not null;

    /// <summary>
    /// Counts one quiz attempt and completes the version when it passed. An already completed version is final: nothing
    /// changes (a later answer just reads it as completed).
    /// </summary>
    public void RecordQuizAttempt(bool passed, DateTimeOffset now)
    {
        if (IsCompleted)
        {
            return;
        }

        QuizAttempts++;
        if (passed)
        {
            CompletedAt = now.ToUniversalTime();
            Completion = HsCompletion.QuizPassed;
        }
    }

    /// <summary>Completes a version that has no quiz. An already completed version is left as it is.</summary>
    public void ConfirmRead(DateTimeOffset now)
    {
        if (IsCompleted)
        {
            return;
        }

        CompletedAt = now.ToUniversalTime();
        Completion = HsCompletion.ReadConfirmed;
    }
}

internal sealed class CandidateHsVersionConfiguration : IEntityTypeConfiguration<CandidateHsVersion>
{
    public void Configure(EntityTypeBuilder<CandidateHsVersion> builder)
    {
        // Completed means both facts are set; a row never carries only one.
        builder.ToTable("candidate_hs_versions", table =>
            table.HasCheckConstraint("ck_candidate_hs_versions_completion_pair", "(completed_at IS NULL) = (completion IS NULL)"));
        builder.HasKey(row => new { row.CandidateId, row.HsDocumentVersionId });
        builder.IsTenantOwned();
        builder.Property(row => row.CandidateId).HasColumnName("candidate_id");
        builder.Property(row => row.HsDocumentVersionId).HasColumnName("hs_document_version_id");
        builder.Property(row => row.QuizAttempts).HasColumnName("quiz_attempts").HasDefaultValue(0);
        builder.Property(row => row.CompletedAt).HasColumnName("completed_at");
        builder.Property(row => row.Completion).HasColumnName("completion").HasConversion<string>().HasMaxLength(20);
        builder.Ignore(row => row.IsCompleted);
        builder.HasOne<Candidate>().WithMany().HasForeignKey(row => row.CandidateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<HsDocumentVersion>().WithMany().HasForeignKey(row => row.HsDocumentVersionId).OnDelete(DeleteBehavior.Restrict);
    }
}
