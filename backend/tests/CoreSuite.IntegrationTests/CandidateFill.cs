using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.IntegrationTests;

/// <summary>The identity values every test candidate is filled with (what the wizard's identity step stores).</summary>
public sealed record FilledDetails(
    DateOnly? DateOfBirth,
    string? Phone,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship);

/// <summary>Fills a candidate through the entity's step methods and submits it, for tests that need a submitted candidate.</summary>
internal static class CandidateFill
{
    public static IdentityDetails Identity(string? phone = null)
    {
        var filled = CandidatesApiTests.Submission;
        return new IdentityDetails(
            "Jane", "Quinn", "Doe", filled.DateOfBirth, filled.Address, phone ?? filled.Phone,
            filled.EmergencyContactName, filled.EmergencyContactRelationship, filled.EmergencyContactPhone);
    }

    /// <summary>The four wizard steps, as the entity stores them. Call while the candidate is editable.</summary>
    public static void Fill(this Candidate candidate, DateTimeOffset now, string? phone = null)
    {
        candidate.SaveIdentity(Identity(phone), now);
        candidate.SaveRightToWork(WorkRightsStatus.NzCitizen, null, now);
        candidate.SaveTaxAndBank("49091850", "M", KiwiSaverStatus.Enrolled, 3.5m, "12-3456-7890123-00", now);
        candidate.SaveHealth(
            new HealthDeclarations(new(false, null), new(false, null), new(false, null), new(true, null), new(true, null)), now);
    }

    /// <summary>Fills the steps and submits; the proof of the right to work counts as uploaded.</summary>
    public static void FillAndSubmit(this Candidate candidate, DateTimeOffset now, string? phone = null)
    {
        candidate.Fill(now, phone);
        candidate.Submit(now, hasRightToWorkDocument: true);
    }
}
