namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>The personal and emergency-contact details provided when the form is submitted.</summary>
public sealed record CandidateSubmission(
    DateOnly? DateOfBirth,
    string? Phone,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship);
