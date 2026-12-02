using System.Globalization;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// Personal information is encrypted by value converters, so the entity and every query work with plain values
/// while the columns only ever hold ciphertext. Encrypted columns cannot be filtered or sorted in SQL.
/// </summary>
internal sealed class CandidateConfiguration(IFieldProtector protector) : IEntityTypeConfiguration<Candidate>
{
    private const string IsoDate = "yyyy-MM-dd";

    public void Configure(EntityTypeBuilder<Candidate> builder)
    {
        var encryptedText = new ValueConverter<string, string>(
            value => protector.Protect(value),
            value => protector.Unprotect(value));
        var encryptedDate = new ValueConverter<DateOnly, string>(
            value => protector.Protect(value.ToString(IsoDate, CultureInfo.InvariantCulture)),
            value => DateOnly.ParseExact(protector.Unprotect(value), IsoDate, CultureInfo.InvariantCulture));

        builder.ToTable("candidates");
        builder.HasKey(candidate => candidate.Id);
        // Ids are created by the entity, never by the database.
        builder.Property(candidate => candidate.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(candidate => candidate.FullName).HasColumnName("full_name").HasMaxLength(Candidate.NameMaxLength);
        builder.Property(candidate => candidate.PositionTitle).HasColumnName("position_title").HasMaxLength(Candidate.PositionTitleMaxLength);
        builder.Property(candidate => candidate.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.Property(candidate => candidate.TokenHash).HasColumnName("token_hash")
            .HasMaxLength(CandidateToken.HashLength).IsFixedLength();
        builder.HasIndex(candidate => candidate.TokenHash).IsUnique().HasDatabaseName("ix_candidates_token_hash");
        builder.Property(candidate => candidate.TokenExpiresAt).HasColumnName("token_expires_at");

        Encrypted(builder.Property(candidate => candidate.Email), "email", encryptedText);
        Encrypted(builder.Property(candidate => candidate.DateOfBirth), "date_of_birth", encryptedDate);
        Encrypted(builder.Property(candidate => candidate.Phone), "phone", encryptedText);
        Encrypted(builder.Property(candidate => candidate.Address), "address", encryptedText);
        Encrypted(builder.Property(candidate => candidate.EmergencyContactName), "emergency_contact_name", encryptedText);
        Encrypted(builder.Property(candidate => candidate.EmergencyContactPhone), "emergency_contact_phone", encryptedText);
        Encrypted(builder.Property(candidate => candidate.EmergencyContactRelationship), "emergency_contact_relationship", encryptedText);

        builder.Property(candidate => candidate.ReviewNote).HasColumnName("review_note").HasMaxLength(Candidate.ReviewNoteMaxLength);
        builder.Property(candidate => candidate.SubmittedAt).HasColumnName("submitted_at");
        builder.Property(candidate => candidate.ConvertedEmployeeId).HasColumnName("converted_employee_id");

        builder.Property(candidate => candidate.CreatedAt).HasColumnName("created_at");
        builder.Property(candidate => candidate.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(candidate => candidate.UpdatedAt).HasColumnName("updated_at");
        builder.Property(candidate => candidate.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }

    // Ciphertext is longer than the plain text and its length varies, so the column is unbounded text.
    private static void Encrypted<TProperty>(PropertyBuilder<TProperty> property, string column, ValueConverter converter) =>
        property.HasColumnName(column).HasColumnType("text").HasConversion(converter);
}
