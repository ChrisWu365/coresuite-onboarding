using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>The wizard data on the candidate: saving steps, who may save, completeness and the submission check.</summary>
public class CandidateOnboardingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 1, 0, 0, TimeSpan.Zero); // 14:00 in Auckland

    private static readonly IdentityDetails Identity = new(
        " Jane ", null, "Doe", new DateOnly(1990, 5, 17), "1 Queen Street", "021 555 0100", "Alex Doe", "Partner", "021 555 0199");

    private static readonly HealthDeclarations Health = new(new(false, null), new(false, null), new(false, null), new(true, null), new(true, null));

    private static Candidate NewCandidate() => Candidate.Create("Jane", "jane@example.com", "Cook", Now).Candidate;

    private static Candidate Complete()
    {
        var candidate = Candidate.Create(
            "Jane", "jane@example.com", "Cook", Now, payRate: 25.5m, startDate: new DateOnly(2026, 12, 20),
            contractTemplateVersionId: Guid.NewGuid()).Candidate;
        candidate.SaveIdentity(Identity, Now);
        candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, new DateOnly(2027, 1, 31), Now);
        candidate.SaveTaxAndBank("136-410-132", "m sl", KiwiSaverStatus.Enrolled, 3.5m, "12 3456 7890123 00", Now);
        candidate.SaveHealth(Health, Now);
        return candidate;
    }

    [Fact]
    [Trait("AC", "AC-10.8")]
    public void The_identity_step_stores_trimmed_values_and_the_optional_middle_name_stays_empty()
    {
        var candidate = NewCandidate();

        candidate.SaveIdentity(Identity, Now);

        Assert.Equal("Jane", candidate.LegalFirstName);
        Assert.Null(candidate.LegalMiddleName);
        Assert.Equal("Doe", candidate.LegalLastName);
        Assert.Equal(new DateOnly(1990, 5, 17), candidate.DateOfBirth);
        Assert.Equal("Partner", candidate.EmergencyContactRelationship);
        Assert.Equal(CandidateStatus.Invited, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-10.8")]
    public void An_invalid_identity_is_refused_naming_the_field_and_changes_nothing()
    {
        var candidate = NewCandidate();

        var exception = Assert.Throws<DomainException>(() => candidate.SaveIdentity(Identity with { LegalLastName = " " }, Now));

        Assert.Equal(ErrorKind.Validation, exception.Error.Kind);
        Assert.Equal("legalLastName", exception.Error.Field);
        Assert.Null(candidate.LegalFirstName);
    }

    [Fact]
    [Trait("AC", "AC-10.9")]
    public void The_visa_expiry_is_checked_against_the_new_zealand_day()
    {
        // 7 December in Auckland: an expiry of the 6th is already past although it is still the 6th in UTC.
        var candidate = NewCandidate();

        Assert.Equal("visaExpiryDate", Assert.Throws<DomainException>(
            () => candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, new DateOnly(2026, 12, 6), Now)).Error.Field);
        candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, new DateOnly(2026, 12, 7), Now);

        Assert.Equal(new DateOnly(2026, 12, 7), candidate.VisaExpiryDate);
    }

    [Fact]
    [Trait("AC", "AC-10.9")]
    public void Changing_to_a_status_without_a_visa_clears_the_expiry_date()
    {
        var candidate = Complete();

        candidate.SaveRightToWork(WorkRightsStatus.NzCitizen, null, Now);

        Assert.Equal(WorkRightsStatus.NzCitizen, candidate.WorkRightsStatus);
        Assert.Null(candidate.VisaExpiryDate);
    }

    [Fact]
    [Trait("AC", "AC-10.11")]
    [Trait("AC", "AC-10.12")]
    [Trait("AC", "AC-10.13")]
    [Trait("AC", "AC-10.14")]
    public void The_tax_step_stores_the_normalised_values()
    {
        var candidate = Complete();

        Assert.Equal("136410132", candidate.IrdNumber);
        Assert.Equal("M SL", candidate.TaxCode);
        Assert.Equal(KiwiSaverStatus.Enrolled, candidate.KiwiSaverStatus);
        Assert.Equal(3.5m, candidate.KiwiSaverRate);
        Assert.Equal("12-3456-7890123-000", candidate.BankAccount);
    }

    [Theory]
    [Trait("AC", "AC-10.11")]
    [Trait("AC", "AC-10.12")]
    [Trait("AC", "AC-10.13")]
    [Trait("AC", "AC-10.14")]
    [InlineData("136410133", "M", KiwiSaverStatus.OptOut, null, "12-3456-7890123-00", "irdNumber")]
    [InlineData("136410132", "ZZ", KiwiSaverStatus.OptOut, null, "12-3456-7890123-00", "taxCode")]
    [InlineData("136410132", "M", KiwiSaverStatus.Enrolled, null, "12-3456-7890123-00", "kiwiSaverRate")]
    [InlineData("136410132", "M", KiwiSaverStatus.OptOut, 3.0, "12-3456-7890123-00", "kiwiSaverRate")]
    [InlineData("136410132", "M", KiwiSaverStatus.OptOut, null, "12-3456-789012-00", "bankAccount")]
    [InlineData("136410132", "M", (KiwiSaverStatus)99, null, "12-3456-7890123-00", "kiwiSaverStatus")]
    public void An_invalid_tax_step_is_refused_naming_the_field_and_changes_nothing(
        string ird, string taxCode, KiwiSaverStatus status, double? rate, string bank, string field)
    {
        var candidate = NewCandidate();

        var exception = Assert.Throws<DomainException>(
            () => candidate.SaveTaxAndBank(ird, taxCode, status, rate is null ? null : (decimal)rate, bank, Now));

        Assert.Equal(field, exception.Error.Field);
        Assert.Null(candidate.IrdNumber);
        Assert.Null(candidate.BankAccount);
    }

    [Fact]
    [Trait("AC", "AC-10.15")]
    public void The_health_step_stores_trimmed_details()
    {
        var candidate = NewCandidate();

        candidate.SaveHealth(Health with { Allergies = new(true, "  Peanuts ") }, Now);

        Assert.Equal("Peanuts", candidate.HealthDeclarations!.Allergies.Details);
        Assert.Equal("allergies.details", Assert.Throws<DomainException>(
            () => candidate.SaveHealth(Health with { Allergies = new(true, null) }, Now)).Error.Field);
    }

    [Fact]
    [Trait("AC", "AC-10.3")]
    [Trait("AC", "AC-10.4")]
    public void A_candidate_without_wizard_data_has_no_completed_step_and_a_legacy_candidate_is_asked_for_the_new_fields()
    {
        var fresh = NewCandidate();
        // A row from before the wizard holds the six old details and none of the new ones: set through the stored-column
        // setters (what loading the row does), not through a step method.
        var legacy = NewCandidate();
        Store(legacy, "date_of_birth", "1990-05-17");
        Store(legacy, "phone", "021");
        Store(legacy, "address", "Street");
        Store(legacy, "emergency_contact_name", "Alex");
        Store(legacy, "emergency_contact_phone", "022");
        Store(legacy, "emergency_contact_relationship", "Partner");

        Assert.Empty(fresh.CompletedSteps(false, Now));
        // The six old fields are there, the legal names are not: the identity step is still open.
        Assert.Equal("021", legacy.Phone);
        Assert.Empty(legacy.CompletedSteps(false, Now));
        Assert.Equal("legalFirstName", legacy.FirstMissingField(false, Now)!.Field);
        Assert.Null(legacy.PayRate);
    }

    private static void Store(Candidate candidate, string column, string value) =>
        Candidate.ProtectedFields.Single(field => field.Column == column).Write(candidate, value);

    [Fact]
    [Trait("AC", "AC-10.4")]
    public void Each_step_counts_as_complete_when_its_own_data_is_there()
    {
        var candidate = NewCandidate();
        candidate.SaveIdentity(Identity, Now);
        Assert.Equal([OnboardingStep.Identity], candidate.CompletedSteps(false, Now));

        candidate.SaveRightToWork(WorkRightsStatus.NzCitizen, null, Now);
        Assert.Equal([OnboardingStep.Identity], candidate.CompletedSteps(false, Now));
        Assert.Equal([OnboardingStep.Identity, OnboardingStep.RightToWork], candidate.CompletedSteps(true, Now));

        candidate.SaveHealth(Health, Now);
        Assert.Equal([OnboardingStep.Identity, OnboardingStep.RightToWork, OnboardingStep.Health], candidate.CompletedSteps(true, Now));
    }

    [Fact]
    [Trait("AC", "AC-10.7")]
    [Trait("AC", "AC-10.10")]
    public void Submitting_names_the_first_missing_field_in_wizard_order()
    {
        var candidate = NewCandidate();
        Assert.Equal("legalFirstName", candidate.FirstMissingField(true, Now)!.Field);

        candidate.SaveIdentity(Identity, Now);
        Assert.Equal("workRightsStatus", candidate.FirstMissingField(true, Now)!.Field);

        candidate.SaveRightToWork(WorkRightsStatus.StudentVisa, new DateOnly(2027, 1, 1), Now);
        Assert.Equal("rightToWorkDocument", candidate.FirstMissingField(false, Now)!.Field);
        Assert.Equal("irdNumber", candidate.FirstMissingField(true, Now)!.Field);

        candidate.SaveTaxAndBank("136410132", "M", KiwiSaverStatus.OptOut, null, "12-3456-7890123-00", Now);
        Assert.Equal("health", candidate.FirstMissingField(true, Now)!.Field);

        candidate.SaveHealth(Health, Now);
        Assert.Null(candidate.FirstMissingField(true, Now));
        var exception = Assert.Throws<DomainException>(() => candidate.Submit(Now, hasRightToWorkDocument: false));
        Assert.Equal(ErrorKind.Validation, exception.Error.Kind);
        Assert.Equal("rightToWorkDocument", exception.Error.Field);
        Assert.Equal(CandidateStatus.Invited, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-10.7")]
    [Trait("AC", "AC-10.9")]
    public void A_visa_that_lapsed_after_its_step_was_saved_counts_as_missing_again()
    {
        var candidate = Complete();
        candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, new DateOnly(2026, 12, 8), Now);
        var lapsed = Now.AddDays(2); // 9 December in Auckland, link still valid

        Assert.Null(candidate.FirstMissingField(true, Now));
        Assert.Contains(OnboardingStep.RightToWork, candidate.CompletedSteps(true, Now));
        var missing = candidate.FirstMissingField(true, lapsed)!;
        Assert.Equal("visaExpiryDate", missing.Field);
        Assert.Equal(ErrorKind.Validation, missing.Kind);
        Assert.DoesNotContain(OnboardingStep.RightToWork, candidate.CompletedSteps(true, lapsed));
        var exception = Assert.Throws<DomainException>(() => candidate.Submit(lapsed, hasRightToWorkDocument: true));
        Assert.Equal("visaExpiryDate", exception.Error.Field);
        Assert.Equal(CandidateStatus.Invited, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-10.7")]
    public void A_complete_candidate_submits_and_the_form_is_then_locked()
    {
        var candidate = Complete();

        candidate.Submit(Now, hasRightToWorkDocument: true);

        Assert.Equal(CandidateStatus.DetailsSubmitted, candidate.Status);
        Assert.Equal(Now, candidate.SubmittedAt);
        Assert.Throws<DomainException>(() => candidate.SaveIdentity(Identity, Now));
        Assert.Throws<DomainException>(() => candidate.SaveRightToWork(WorkRightsStatus.NzCitizen, null, Now));
        Assert.Throws<DomainException>(() => candidate.SaveTaxAndBank("136410132", "M", KiwiSaverStatus.OptOut, null, "12-3456-7890123-00", Now));
        Assert.Throws<DomainException>(() => candidate.SaveHealth(Health, Now));
        Assert.Throws<DomainException>(() => candidate.Submit(Now, hasRightToWorkDocument: true));
    }

    [Fact]
    [Trait("AC", "AC-10.6")]
    public void An_expired_link_refuses_every_step_and_the_submission()
    {
        var candidate = Complete();
        var later = candidate.TokenExpiresAt;

        Assert.Throws<DomainException>(() => candidate.SaveIdentity(Identity, later));
        Assert.Throws<DomainException>(() => candidate.SaveHealth(Health, later));
        Assert.Throws<DomainException>(() => candidate.Submit(later, hasRightToWorkDocument: true));
        Assert.Equal(CandidateStatus.Invited, candidate.Status);
    }

    [Theory]
    [Trait("AC", "AC-10.1")]
    [Trait("AC", "AC-10.2")]
    [InlineData(25.5, true)]
    [InlineData(0.01, true)]
    [InlineData(1000, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(1000.01, false)]
    [InlineData(25.555, false)]
    public void The_pay_rate_is_above_zero_at_most_1000_with_two_decimals(double rate, bool valid)
    {
        var payRate = (decimal)rate;

        Assert.Equal(valid, Candidate.CheckPayRate(payRate) is null);
        if (valid)
        {
            Assert.Equal(payRate, Candidate.Create("Jane", "jane@example.com", "Cook", Now, payRate, " 021 555 0100 ").Candidate.PayRate);
        }
        else
        {
            Assert.Equal("payRate", Assert.Throws<DomainException>(() => Candidate.Create("Jane", "jane@example.com", "Cook", Now, payRate)).Error.Field);
        }
    }

    [Fact]
    [Trait("AC", "AC-10.1")]
    public void The_invite_mobile_phone_is_trimmed_optional_and_capped()
    {
        Assert.Equal("021 555 0100", Candidate.Create("Jane", "jane@example.com", "Cook", Now, 20m, " 021 555 0100 ").Candidate.Phone);
        Assert.Null(Candidate.Create("Jane", "jane@example.com", "Cook", Now, 20m, "  ").Candidate.Phone);
        Assert.Null(Candidate.Create("Jane", "jane@example.com", "Cook", Now).Candidate.Phone);
        Assert.Throws<DomainException>(() => Candidate.Create("Jane", "jane@example.com", "Cook", Now, 20m, new string('1', 51)));
    }
}
