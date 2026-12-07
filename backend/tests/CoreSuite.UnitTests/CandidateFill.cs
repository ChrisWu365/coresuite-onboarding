using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.UnitTests;

/// <summary>Fills a candidate through the entity's step methods and submits it, for tests that need a submitted candidate.</summary>
internal static class CandidateFill
{
    public static readonly IdentityDetails ValidIdentity = new(
        "Jane", "Quinn", "Doe", new DateOnly(1990, 5, 17), "1 Queen Street, Auckland", "021 555 0100", "Alex Doe", "Partner", "021 555 0199");

    public static readonly HealthDeclarations ValidHealth = new(new(false, null), new(false, null), new(false, null), new(true, null), new(true, null));

    /// <summary>The four wizard steps, as the entity stores them. Call while the candidate is editable.</summary>
    public static void Fill(this Candidate candidate, DateTimeOffset now, IdentityDetails? identity = null)
    {
        candidate.SaveIdentity(identity ?? ValidIdentity, now);
        candidate.SaveRightToWork(WorkRightsStatus.NzCitizen, null, now);
        candidate.SaveTaxAndBank("49091850", "M", KiwiSaverStatus.Enrolled, 3.5m, "12-3456-7890123-00", now);
        candidate.SaveHealth(ValidHealth, now);
    }

    /// <summary>Fills the steps and submits; the proof of the right to work counts as uploaded.</summary>
    public static void FillAndSubmit(this Candidate candidate, DateTimeOffset now, IdentityDetails? identity = null)
    {
        candidate.Fill(now, identity);
        candidate.Submit(now, hasRightToWorkDocument: true);
    }
}
