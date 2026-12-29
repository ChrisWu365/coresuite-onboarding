using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreSuite.Modules.Hr.Employees;

internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public const string Table = "employees";

    public const string UniqueEmailIndex = "ux_employees_email_fingerprint";

    public const string InactiveEmailIndex = "ix_employees_email_fingerprint_inactive";

    public const string UniqueCandidateIndex = "ux_employees_candidate_id";

    public const string UniquePreviousEmployeeIndex = "ux_employees_previous_employee_id";

    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable(Table);
        builder.HasKey(employee => employee.Id);
        builder.IsTenantOwned();
        builder.IsReferencedWithinTenant("employees");
        // Ids are created by the entity, never by the database.
        builder.Property(employee => employee.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(employee => employee.FullName).HasColumnName("full_name").HasMaxLength(Employee.NameMaxLength);
        builder.Property(employee => employee.PositionTitle).HasColumnName("position_title").HasMaxLength(Employee.PositionTitleMaxLength);
        builder.Property(employee => employee.StartDate).HasColumnName("start_date").HasColumnType("date");
        builder.Property(employee => employee.OffboardingDate).HasColumnName("offboarding_date").HasColumnType("date");
        builder.Property(employee => employee.EndDate).HasColumnName("end_date").HasColumnType("date");
        builder.Property(employee => employee.LifecycleStatus).HasColumnName("lifecycle_status").HasConversion<string>().HasMaxLength(30);

        builder.Property(employee => employee.StatusBeforeOffboarding).HasColumnName("status_before_offboarding")
            .HasConversion<string>().HasMaxLength(30);

        // One employee per candidate. The unique index is what finally refuses a second activation of the same
        // candidate; an activated candidate cannot be deleted from under its employee.
        // An imported employee has none: PostgreSQL keeps NULLs distinct in the index and skips the foreign key for them.
        builder.Property(employee => employee.CandidateId).HasColumnName("candidate_id").IsRequired(false);
        builder.HasOne<Candidate>()
            .WithOne()
            .HasForeignKey<Employee>(employee => employee.CandidateId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(TenantModel.Property, nameof(Employee.CandidateId)).IsUnique().HasDatabaseName(UniqueCandidateIndex);

        // A record is rehired at most once; returns form a chain of records, each pointing at the one before.
        builder.Property(employee => employee.PreviousEmployeeId).HasColumnName("previous_employee_id");
        builder.HasOne<Employee>()
            .WithMany()
            .HasForeignKey(employee => employee.PreviousEmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(TenantModel.Property, nameof(Employee.PreviousEmployeeId)).IsUnique().HasDatabaseName(UniquePreviousEmployeeIndex);

        // Personal information: the plain property is not mapped. The column is a shadow property holding
        // ciphertext, written and read by FieldEncryptionInterceptor. A plain property that is neither ignored
        // here nor listed in Employee.ProtectedFields would be stored unencrypted.
        builder.Ignore(employee => employee.Email);
        builder.Ignore(employee => employee.DateOfBirth);
        builder.Ignore(employee => employee.Phone);
        builder.Ignore(employee => employee.Address);
        builder.Ignore(employee => employee.EmergencyContactName);
        builder.Ignore(employee => employee.EmergencyContactPhone);
        builder.Ignore(employee => employee.EmergencyContactRelationship);
        builder.Ignore(employee => employee.OffboardingNotes);
        builder.Ignore(employee => employee.IrdNumber);
        builder.Ignore(employee => employee.BankAccount);
        builder.Ignore(employee => employee.TaxCode);
        builder.Ignore(employee => employee.KiwiSaverStatus);
        builder.Ignore(employee => employee.KiwiSaverRate);
        builder.Ignore(employee => employee.WorkRightsStatus);
        builder.Ignore(employee => employee.VisaExpiryDate);
        foreach (var field in Employee.ProtectedFields)
        {
            // Ciphertext is longer than the plain text and its length varies, so the column is unbounded text.
            builder.Property<string>(field.ShadowProperty).HasColumnName(field.Column).HasColumnType("text").IsRequired(field.Required);
            if (field.Index is { } index)
            {
                builder.Property<string>(index.Column).HasColumnName(index.Column).HasMaxLength(BlindIndex.Length).IsRequired(false);
            }
        }
        // The last line of defence behind the advisory lock of PersonEmails: two employed people of one tenant never share an address (another tenant may employ the same person).
        // Inactive is final, so an ended employee frees the address and no status change can break the index.
        builder.HasIndex(TenantModel.Property, PersonEmails.IndexColumn).IsUnique().HasDatabaseName(UniqueEmailIndex)
            .HasFilter("email_fingerprint IS NOT NULL AND lifecycle_status <> 'Inactive'");

        // Serves the former-employee lookup of a rehire (PersonEmails.FormerEmployeeIdAsync): the unique index above holds
        // employed rows only. A named index, so it is not merged with the unique one on the same column.
        builder.HasIndex([PersonEmails.IndexColumn], InactiveEmailIndex).HasDatabaseName(InactiveEmailIndex)
            .HasFilter("lifecycle_status = 'Inactive'");

        // A lost update matters here (docs/rules/01-backend-dotnet.md section 5): a stale page must not remove a visa date unseen.
        builder.Property(employee => employee.Version).HasColumnName("xmin").HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.Property(employee => employee.CreatedAt).HasColumnName("created_at");
        builder.Property(employee => employee.CreatedBy).HasColumnName("created_by").HasMaxLength(100);
        builder.Property(employee => employee.UpdatedAt).HasColumnName("updated_at");
        builder.Property(employee => employee.UpdatedBy).HasColumnName("updated_by").HasMaxLength(100);
    }
}
