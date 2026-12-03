namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// The optional part of an employee: the personal and emergency-contact details (encrypted at rest) and the
/// day employment starts. Replaced as a whole; a null or blank value means "none".
/// </summary>
public sealed record EmployeeProfile(
    DateOnly? DateOfBirth,
    string? Phone,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship,
    DateOnly? StartDate);
