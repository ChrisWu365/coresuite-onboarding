using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>The database refuses a closing whose fields do not fit its outcome, whatever writes the table (slice 49).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateClosingConstraintTests(ApiFactory factory)
{
    private async Task<Guid> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        return (await CandidatesApiTests.CreateAsync(admin, $"constraint-{Guid.NewGuid():N}@example.com")).Candidate.Id;
    }

    private Task<int> WriteAsync(Guid id, string? outcome, bool date, string? way, string? condition) =>
        factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"""
            UPDATE hr.candidates
            SET closing_outcome = {outcome}::text, withdrew_on = CASE WHEN {date} THEN DATE '2027-01-05' END,
                withdrew_by = {way}::text, unmet_condition = {condition}::text
            WHERE id = {id}
            """));

    [Theory]
    [InlineData("Withdrew", false, "Phone", null)]
    [InlineData("Withdrew", true, null, null)]
    [InlineData("ConditionNotMet", false, null, null)]
    [InlineData(null, true, "Phone", null)]
    [InlineData(null, false, null, "RightToWork")]
    [InlineData("EnteredInError", false, null, "RightToWork")]
    [InlineData("Vanished", false, null, null)]
    [Trait("AC", "AC-49.2")]
    public async Task Fields_that_do_not_fit_the_outcome_are_refused(string? outcome, bool date, string? way, string? condition)
    {
        var id = await NewCandidateAsync();

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => WriteAsync(id, outcome, date, way, condition));

        var postgres = Assert.IsType<PostgresException>(exception is PostgresException ? exception : exception.InnerException);
        Assert.Equal((PostgresErrorCodes.CheckViolation, "ck_candidates_closing_fields"), (postgres.SqlState, postgres.ConstraintName));
    }

    [Fact]
    [Trait("AC", "AC-49.2")]
    public async Task A_complete_withdrawal_is_accepted()
    {
        var id = await NewCandidateAsync();

        Assert.Equal(1, await WriteAsync(id, "Withdrew", true, "Phone", null));
    }
}
