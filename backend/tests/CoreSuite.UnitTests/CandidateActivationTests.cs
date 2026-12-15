using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

/// <summary>The entity rules of the activation (Slice 17): what the employee is created from, and when it is refused.</summary>
public class CandidateActivationTests
{
    private static readonly DateOnly Today = WorkCalendar.Today(CandidateTransitionTests.Now);

    /// <summary>A candidate ready for activation whose right to work is a work visa ending on <paramref name="expiry"/>.</summary>
    private static Candidate ReadyWithVisa(DateOnly expiry)
    {
        var now = CandidateTransitionTests.Now;
        var candidate = CandidateTransitionTests.NewCandidate();
        candidate.SaveIdentity(CandidateFill.ValidIdentity, now);
        candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, expiry, now);
        candidate.SaveTaxAndBank("49091850", "M", KiwiSaverStatus.Enrolled, 3.5m, "12-3456-7890123-00", now);
        candidate.SaveHealth(CandidateFill.ValidHealth, now);
        candidate.Submit(now, hasRightToWorkDocument: true);
        candidate.AgreementGeneratedOnSubmit();
        candidate.SignAgreement();
        candidate.CompleteInduction();
        return candidate;
    }

    [Fact]
    [Trait("AC", "AC-17.3")]
    public void Activating_a_ready_candidate_creates_an_active_employee_with_its_details_and_closes_the_candidate()
    {
        var candidate = InStatus(CandidateStatus.ReadyForActivation);

        var employee = candidate.Activate(Today);

        Assert.Equal(7, employee.Id.Version);
        Assert.Equal(candidate.Id, employee.CandidateId);
        Assert.Equal("Jane Doe", employee.FullName);
        Assert.Equal("jane@example.com", employee.Email);
        Assert.Equal("Site Manager", employee.PositionTitle);
        Assert.Equal(LifecycleStatus.Active, employee.LifecycleStatus);
        Assert.Equal(new DateOnly(2026, 12, 20), employee.StartDate);
        Assert.Equal(employee.Id, candidate.ConvertedEmployeeId);
        Assert.Equal(CandidateStatus.Active, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-17.3")]
    [Trait("AC", "AC-17.15a")]
    public void The_employee_gets_a_copy_of_the_payroll_and_right_to_work_details_and_the_candidate_keeps_its_own()
    {
        var candidate = InStatus(CandidateStatus.ReadyForActivation);

        var employee = candidate.Activate(Today);

        Assert.Equal("049091850", employee.IrdNumber);
        Assert.Equal("M", employee.TaxCode);
        Assert.Equal(KiwiSaverStatus.Enrolled, employee.KiwiSaverStatus);
        Assert.Equal(3.5m, employee.KiwiSaverRate);
        Assert.Equal("12-3456-7890123-000", employee.BankAccount);
        Assert.Equal(WorkRightsStatus.NzCitizen, employee.WorkRightsStatus);
        Assert.Null(employee.VisaExpiryDate);
        Assert.Equal(employee.IrdNumber, candidate.IrdNumber);
        Assert.Equal(employee.BankAccount, candidate.BankAccount);
    }

    [Theory]
    [InlineData(CandidateStatus.Invited)]
    [InlineData(CandidateStatus.DetailsSubmitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ContractReady)]
    [InlineData(CandidateStatus.ContractSigned)]
    [InlineData(CandidateStatus.Rejected)]
    [Trait("AC", "AC-17.8")]
    [Trait("AC", "AC-17.12")]
    public void A_candidate_that_is_not_ready_for_activation_cannot_be_activated_and_nothing_changes(CandidateStatus status)
    {
        var candidate = InStatus(status);

        var exception = Assert.Throws<DomainException>(() => candidate.Activate(Today));

        Assert.Equal($"'Activate' is not allowed while the candidate is {status}.", exception.Message);
        Assert.Null(candidate.ConvertedEmployeeId);
        Assert.Equal(status, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-17.7")]
    public void A_candidate_is_activated_only_once()
    {
        var candidate = InStatus(CandidateStatus.ReadyForActivation);
        var employee = candidate.Activate(Today);

        var exception = Assert.Throws<DomainException>(() => candidate.Activate(Today));

        Assert.Equal("The candidate has already been activated as an employee.", exception.Message);
        Assert.Equal(employee.Id, candidate.ConvertedEmployeeId);
        Assert.Equal(CandidateStatus.Active, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-17.9")]
    public void A_visa_that_lapsed_before_today_blocks_the_activation_and_changes_nothing()
    {
        var candidate = ReadyWithVisa(Today.AddDays(1));

        var exception = Assert.Throws<DomainException>(() => candidate.Activate(Today.AddDays(2)));

        Assert.Equal("right_to_work_expired", exception.Error.Code);
        Assert.Equal(ErrorKind.Conflict, exception.Error.Kind);
        Assert.Null(candidate.ConvertedEmployeeId);
        Assert.Equal(CandidateStatus.ReadyForActivation, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-17.9")]
    public void A_visa_that_ends_today_still_allows_the_activation_and_is_copied()
    {
        var candidate = ReadyWithVisa(Today.AddDays(1));

        var employee = candidate.Activate(Today.AddDays(1));

        Assert.Equal(WorkRightsStatus.WorkVisa, employee.WorkRightsStatus);
        Assert.Equal(Today.AddDays(1), employee.VisaExpiryDate);
    }

    [Fact]
    [Trait("AC", "AC-17.6")]
    public void A_converted_candidate_no_longer_accepts_admin_documents()
    {
        var candidate = InStatus(CandidateStatus.ReadyForActivation);
        candidate.Activate(Today);

        var exception = Assert.Throws<DomainException>(candidate.EnsureAcceptsAdminDocuments);

        Assert.Equal("The candidate has been converted to an employee; documents can no longer be added here.", exception.Message);
    }

    [Fact]
    [Trait("AC", "AC-17.13")]
    public void An_active_employee_refuses_a_second_activation_and_a_new_one_can_still_be_offboarded()
    {
        var employee = InStatus(CandidateStatus.ReadyForActivation).Activate(Today);

        Assert.Throws<DomainException>(employee.Activate);
        Assert.Equal(LifecycleStatus.Active, employee.LifecycleStatus);
        employee.StartOffboarding(new DateOnly(2027, 1, 31), null, Today);
        Assert.Equal(LifecycleStatus.OffboardingInProgress, employee.LifecycleStatus);
        Assert.Throws<DomainException>(employee.Activate);
    }

    [Fact]
    [Trait("AC", "AC-17.13")]
    public void An_employee_created_without_activation_stays_onboarding_and_can_still_be_offboarded()
    {
        var legacy = Employee.Create(Guid.CreateVersion7(), "Old Row", "old@example.com", "Cook");

        Assert.Equal(LifecycleStatus.OnboardingInProgress, legacy.LifecycleStatus);
        legacy.StartOffboarding(new DateOnly(2027, 1, 31), null, Today);
        Assert.Equal(LifecycleStatus.OffboardingInProgress, legacy.LifecycleStatus);
    }
}
