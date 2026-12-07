using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.UnitTests;

/// <summary>The value rules of the wizard steps: right to work, tax code, KiwiSaver and the health follow-up rule.</summary>
public class OnboardingRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);

    [Theory]
    [Trait("AC", "AC-10.9")]
    [InlineData(WorkRightsStatus.WorkVisa, true)]
    [InlineData(WorkRightsStatus.StudentVisa, true)]
    [InlineData(WorkRightsStatus.NzCitizen, false)]
    [InlineData(WorkRightsStatus.AuCitizen, false)]
    [InlineData(WorkRightsStatus.NzResident, false)]
    public void Only_the_two_visa_statuses_have_an_expiry_date(WorkRightsStatus status, bool visa)
    {
        Assert.Equal(visa, WorkRights.RequiresVisaExpiry(status));
        Assert.Equal(visa ? "visaExpiryDate" : null, WorkRights.CheckExpiry(status, null, Today)?.Field);
        Assert.Equal(visa ? null : "visaExpiryDate", WorkRights.CheckExpiry(status, Today, Today)?.Field);
    }

    [Fact]
    [Trait("AC", "AC-10.9")]
    public void A_visa_expiry_of_today_or_later_is_accepted_and_yesterday_is_not()
    {
        Assert.Null(WorkRights.CheckExpiry(WorkRightsStatus.WorkVisa, Today, Today));
        Assert.Null(WorkRights.CheckExpiry(WorkRightsStatus.StudentVisa, Today.AddYears(2), Today));
        Assert.Equal("visaExpiryDate", WorkRights.CheckExpiry(WorkRightsStatus.WorkVisa, Today.AddDays(-1), Today)?.Field);
    }

    [Fact]
    [Trait("AC", "AC-10.9")]
    public void Today_is_the_new_zealand_day()
    {
        // 23:30 UTC on 6 December is already 7 December (12:30) in Auckland.
        Assert.Equal(new DateOnly(2026, 12, 7), WorkCalendar.Today(new DateTimeOffset(2026, 12, 6, 23, 30, 0, TimeSpan.Zero)));
    }

    [Theory]
    [Trait("AC", "AC-10.12")]
    [InlineData("M", "M")]
    [InlineData("m sl", "M SL")]
    [InlineData("  ME   SL ", "ME SL")]
    [InlineData("wt", "WT")]
    [InlineData("STC", "STC")]
    public void A_listed_tax_code_is_accepted_in_the_spelling_of_the_list(string input, string expected)
    {
        Assert.True(TaxCodes.TryNormalize(input, out var code));
        Assert.Equal(expected, code);
    }

    [Theory]
    [Trait("AC", "AC-10.12")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("XX")]
    [InlineData("MSL")]
    [InlineData("M  SLX")]
    [InlineData("SB SL EXTRA")]
    public void Any_other_tax_code_is_refused(string? input)
    {
        Assert.False(TaxCodes.TryNormalize(input, out _));
    }

    [Fact]
    [Trait("AC", "AC-10.12")]
    public void The_list_is_exactly_the_nineteen_ir330_codes()
    {
        Assert.Equal(19, TaxCodes.All.Count);
        Assert.Equal(19, TaxCodes.All.Distinct().Count());
    }

    [Theory]
    [Trait("AC", "AC-10.13")]
    [InlineData(KiwiSaverStatus.Enrolled, 3.0, null)]
    [InlineData(KiwiSaverStatus.Enrolled, 3.5, null)]
    [InlineData(KiwiSaverStatus.Enrolled, 4.0, null)]
    [InlineData(KiwiSaverStatus.Enrolled, 6.0, null)]
    [InlineData(KiwiSaverStatus.Enrolled, 8.0, null)]
    [InlineData(KiwiSaverStatus.Enrolled, 10.0, null)]
    [InlineData(KiwiSaverStatus.Enrolled, 5.0, "kiwiSaverRate")]
    [InlineData(KiwiSaverStatus.Enrolled, null, "kiwiSaverRate")]
    [InlineData(KiwiSaverStatus.OptOut, null, null)]
    [InlineData(KiwiSaverStatus.OptOut, 3.0, "kiwiSaverRate")]
    [InlineData(KiwiSaverStatus.SavingsSuspension, null, null)]
    [InlineData(KiwiSaverStatus.SavingsSuspension, 4.0, "kiwiSaverRate")]
    [InlineData(KiwiSaverStatus.NotEligible, null, null)]
    [InlineData(KiwiSaverStatus.NotEligible, 10.0, "kiwiSaverRate")]
    public void Only_an_enrolled_candidate_gives_one_of_the_six_rates(KiwiSaverStatus status, double? rate, string? errorField)
    {
        Assert.Equal(errorField, KiwiSaver.CheckRate(status, rate is null ? null : (decimal)rate)?.Field);
    }

    [Theory]
    [Trait("AC", "AC-10.15")]
    [InlineData(HealthQuestion.CommunicableIllness, true, true)]
    [InlineData(HealthQuestion.CommunicableIllness, false, false)]
    [InlineData(HealthQuestion.SkinCondition, true, true)]
    [InlineData(HealthQuestion.SkinCondition, false, false)]
    [InlineData(HealthQuestion.Allergies, true, true)]
    [InlineData(HealthQuestion.Allergies, false, false)]
    [InlineData(HealthQuestion.ChillerFitness, true, false)]
    [InlineData(HealthQuestion.ChillerFitness, false, true)]
    [InlineData(HealthQuestion.ManualLifting, true, false)]
    [InlineData(HealthQuestion.ManualLifting, false, true)]
    public void Follow_up_is_needed_for_yes_to_illness_skin_allergy_and_no_to_chiller_lifting(HealthQuestion question, bool yes, bool followUp)
    {
        Assert.Equal(followUp, HealthDeclarations.NeedsFollowUp(question, yes));
    }

    [Fact]
    [Trait("AC", "AC-10.15")]
    public void Details_are_required_exactly_where_the_answer_needs_follow_up_and_capped_at_500()
    {
        var quiet = new HealthDeclarations(new(false, null), new(false, null), new(false, null), new(true, null), new(true, null));
        Assert.Empty(HealthDeclarations.Check(quiet));

        var flagged = new HealthDeclarations(new(true, " "), new(true, null), new(true, ""), new(false, null), new(false, null));
        var errors = HealthDeclarations.Check(flagged);
        Assert.Equal(
            ["communicableIllness.details", "skinCondition.details", "allergies.details", "chillerFitness.details", "manualLifting.details"],
            errors.Select(error => error.Field));

        var atLimit = quiet with { Allergies = new(false, new string('x', 500)) };
        var overLimit = quiet with { Allergies = new(false, new string('x', 501)) };
        Assert.Empty(HealthDeclarations.Check(atLimit));
        Assert.Equal("allergies.details", Assert.Single(HealthDeclarations.Check(overLimit)).Field);
    }

    [Fact]
    [Trait("AC", "AC-10.15")]
    public void A_missing_answer_is_refused_by_name_and_the_declarations_round_trip_through_json()
    {
        Assert.Equal("communicableIllness", HealthDeclarations.Check(null)[0].Field);

        var declarations = new HealthDeclarations(new(true, "Cough"), new(false, null), new(true, "Nuts"), new(true, null), new(false, "Back"));
        Assert.Equal(declarations, HealthDeclarations.FromJson(declarations.ToJson()));
    }
}
