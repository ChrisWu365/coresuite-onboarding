using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Candidates;

internal sealed class CandidateConfiguration : IEntityTypeConfiguration<Candidate>
{
    public const string Table = "candidates";

    public void Configure(EntityTypeBuilder<Candidate> builder)
    {
        // Each closing outcome has exactly its own fields (slice 49). CASE, because a comparison with NULL would let a row pass.
        builder.ToTable(Table, table => table.HasCheckConstraint(
            "ck_candidates_closing_fields",
            """
            CASE COALESCE(closing_outcome, '')
                WHEN '' THEN withdrew_on IS NULL AND withdrew_by IS NULL AND unmet_condition IS NULL
                WHEN 'Withdrew' THEN withdrew_on IS NOT NULL AND withdrew_by IS NOT NULL AND unmet_condition IS NULL
                WHEN 'ConditionNotMet' THEN withdrew_on IS NULL AND withdrew_by IS NULL AND unmet_condition IS NOT NULL
                WHEN 'EnteredInError' THEN withdrew_on IS NULL AND withdrew_by IS NULL AND unmet_condition IS NULL
                ELSE FALSE
            END
            """));
        builder.HasKey(candidate => candidate.Id);
        builder.IsTenantOwned();
        builder.IsReferencedWithinTenant("candidates");
        // Ids are created by the entity, never by the database.
        builder.Property(candidate => candidate.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(candidate => candidate.FullName).HasColumnName("full_name").HasMaxLength(Candidate.NameMaxLength);
        builder.Property(candidate => candidate.PositionTitle).HasColumnName("position_title").HasMaxLength(Candidate.PositionTitleMaxLength);
        builder.Property(candidate => candidate.PayRate).HasColumnName("pay_rate").HasPrecision(8, 2);
        builder.Property(candidate => candidate.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.Property(candidate => candidate.TokenHash).HasColumnName("token_hash")
            .HasMaxLength(LinkToken.HashLength).IsFixedLength();
        builder.HasIndex(candidate => candidate.TokenHash).IsUnique().HasDatabaseName("ix_candidates_token_hash");
        builder.Property(candidate => candidate.TokenExpiresAt).HasColumnName("token_expires_at");

        // Personal information: the plain properties are not mapped. Each column is a shadow property holding
        // ciphertext, written and read by FieldEncryptionInterceptor. A plain property that is neither ignored
        // here nor listed in Candidate.ProtectedFields would be stored unencrypted.
        builder.Ignore(candidate => candidate.Email);
        builder.Ignore(candidate => candidate.DateOfBirth);
        builder.Ignore(candidate => candidate.Phone);
        builder.Ignore(candidate => candidate.Address);
        builder.Ignore(candidate => candidate.EmergencyContactName);
        builder.Ignore(candidate => candidate.EmergencyContactPhone);
        builder.Ignore(candidate => candidate.EmergencyContactRelationship);
        builder.Ignore(candidate => candidate.LegalFirstName);
        builder.Ignore(candidate => candidate.LegalMiddleName);
        builder.Ignore(candidate => candidate.LegalLastName);
        builder.Ignore(candidate => candidate.WorkRightsStatus);
        builder.Ignore(candidate => candidate.VisaExpiryDate);
        builder.Ignore(candidate => candidate.IrdNumber);
        builder.Ignore(candidate => candidate.TaxCode);
        builder.Ignore(candidate => candidate.KiwiSaverStatus);
        builder.Ignore(candidate => candidate.KiwiSaverRate);
        builder.Ignore(candidate => candidate.BankAccount);
        builder.Ignore(candidate => candidate.HealthDeclarations);
        builder.Ignore(candidate => candidate.UnmetCondition);
        // Slice 63: the note is in review_note_encrypted. The column review_note of before stays in the database, unmapped and empty:
        // older code that fills it again is emptied by the next start (NoteEncryption).
        builder.Ignore(candidate => candidate.ReviewNote);
        foreach (var field in Candidate.ProtectedFields)
        {
            // Ciphertext is longer than the plain text and its length varies, so the column is unbounded text.
            builder.Property<string>(field.ShadowProperty).HasColumnName(field.Column).HasColumnType("text").IsRequired(field.Required);
            if (field.Index is { } index)
            {
                builder.Property<string>(index.Column).HasColumnName(index.Column).HasMaxLength(BlindIndex.Length).IsRequired(false);
            }
        }
        // Equality lookups for the duplicate-email rule (see PersonEmails). Not unique: several candidates may share
        // an address (a rejected one, then a new invitation). The employees index is unique (EmployeeConfiguration).
        builder.HasIndex(PersonEmails.IndexColumn).HasDatabaseName("ix_candidates_email_fingerprint");

        // What happened when a signed candidate was closed: process facts. The unmet condition is personal and is one of the protected fields.
        builder.Property(candidate => candidate.ClosingOutcome).HasColumnName("closing_outcome").HasConversion<string>().HasMaxLength(20);
        builder.Property(candidate => candidate.WithdrewOn).HasColumnName("withdrew_on").HasColumnType("date");
        builder.Property(candidate => candidate.WithdrewBy).HasColumnName("withdrew_by").HasConversion<string>().HasMaxLength(20);
        builder.Property(candidate => candidate.SubmittedAt).HasColumnName("submitted_at");
        // The employee a candidate became cannot be deleted from under it, and belongs to this candidate only.
        builder.Property(candidate => candidate.ConvertedEmployeeId).HasColumnName("converted_employee_id");
        builder.HasOne<Employee>()
            .WithOne()
            .HasForeignKey<Candidate>(candidate => candidate.ConvertedEmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(TenantModel.Property, nameof(Candidate.ConvertedEmployeeId)).IsUnique().HasDatabaseName("ux_candidates_converted_employee_id");

        // The agreement terms fixed at the invite. Not personal information, so not encrypted.
        builder.Property(candidate => candidate.StartDate).HasColumnName("start_date").HasColumnType("date");
        builder.Property(candidate => candidate.RequireReviewBeforeContract).HasColumnName("require_review_before_contract").HasDefaultValue(false);
        builder.Property(candidate => candidate.ContractTemplateVersionId).HasColumnName("contract_template_version_id");
        builder.HasOne<ContractTemplateVersion>()
            .WithMany()
            .HasForeignKey(candidate => candidate.ContractTemplateVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(candidate => candidate.CreatedAt).HasColumnName("created_at");
        builder.Property(candidate => candidate.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(candidate => candidate.UpdatedAt).HasColumnName("updated_at");
        builder.Property(candidate => candidate.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}
