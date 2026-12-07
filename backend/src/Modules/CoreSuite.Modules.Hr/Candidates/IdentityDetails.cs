using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>Step 1 of the wizard: who the candidate legally is and how to reach them and their emergency contact.</summary>
public sealed record IdentityDetails(
    string? LegalFirstName,
    string? LegalMiddleName,
    string? LegalLastName,
    DateOnly? DateOfBirth,
    string? Address,
    string? Phone,
    string? EmergencyContactName,
    string? EmergencyContactRelationship,
    string? EmergencyContactPhone)
{
    /// <summary>Every problem of the details, one per field, for a request validator and the entity alike.</summary>
    internal IReadOnlyList<Error> Check(DateOnly today)
    {
        var errors = new List<Error>();
        Text(errors, "legalFirstName", "Legal first name", LegalFirstName, Candidate.LegalNameMaxLength, required: true);
        Text(errors, "legalMiddleName", "Legal middle name", LegalMiddleName, Candidate.LegalNameMaxLength, required: false);
        Text(errors, "legalLastName", "Legal last name", LegalLastName, Candidate.LegalNameMaxLength, required: true);
        if (DateOfBirth is not { } dateOfBirth)
        {
            errors.Add(OnboardingErrors.Invalid("dateOfBirth", "Date of birth is required."));
        }
        else if (dateOfBirth >= today)
        {
            errors.Add(OnboardingErrors.Invalid("dateOfBirth", "Date of birth must be in the past."));
        }
        else if (dateOfBirth < today.AddYears(-Candidate.MaxAgeYears))
        {
            errors.Add(OnboardingErrors.Invalid("dateOfBirth", $"Date of birth must be within the last {Candidate.MaxAgeYears} years."));
        }

        Text(errors, "address", "Address", Address, Candidate.AddressMaxLength, required: true);
        Text(errors, "phone", "Mobile phone", Phone, Candidate.PhoneMaxLength, required: true);
        Text(errors, "emergencyContactName", "Emergency contact name", EmergencyContactName, Candidate.NameMaxLength, required: true);
        Text(errors, "emergencyContactRelationship", "Emergency contact relationship", EmergencyContactRelationship,
            Candidate.RelationshipMaxLength, required: true);
        Text(errors, "emergencyContactPhone", "Emergency contact phone", EmergencyContactPhone, Candidate.PhoneMaxLength, required: true);
        return errors;
    }

    private static void Text(List<Error> errors, string field, string label, string? value, int maxLength, bool required)
    {
        var length = value?.Trim().Length ?? 0;
        if (length == 0 && required)
        {
            errors.Add(OnboardingErrors.Invalid(field, $"{label} is required."));
        }
        else if (length > maxLength)
        {
            errors.Add(OnboardingErrors.Invalid(field, $"{label} must be at most {maxLength} characters."));
        }
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
