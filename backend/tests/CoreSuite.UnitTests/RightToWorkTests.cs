using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>Slice 56: the rules of the right to work: the warning window and the correction of an employee.</summary>
public class RightToWorkTests
{
    private static readonly DateOnly Today = new(2027, 3, 15);

    private static Employee NewEmployee() => Employee.Import(
        "Ann Lee", "ann@example.com", "Cook", new EmployeeProfile(null, null, null, null, null, null, new DateOnly(2025, 1, 1)), Today);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(90, true)]
    [InlineData(91, false)]
    [Trait("AC", "AC-56.11")]
    [Trait("AC", "AC-56.12")]
    public void A_visa_expires_soon_from_today_up_to_day_90(int days, bool soon)
    {
        Assert.Equal(soon, WorkRights.VisaExpiresSoonOn(Today.AddDays(days), Today));
        Assert.Equal(days < 0, WorkRights.VisaExpiredOn(Today.AddDays(days), Today));
    }

    [Fact]
    [Trait("AC", "AC-56.11")]
    public void Without_a_date_nothing_expires_soon()
    {
        Assert.False(WorkRights.VisaExpiresSoonOn(null, Today));
        Assert.Equal(90, WorkRights.ExpiryWarningDays);
    }

    [Theory]
    [InlineData(WorkRightsStatus.NzCitizen)]
    [InlineData(WorkRightsStatus.AuCitizen)]
    [InlineData(WorkRightsStatus.NzResident)]
    [InlineData(WorkRightsStatus.WorkVisa)]
    [InlineData(WorkRightsStatus.StudentVisa)]
    [Trait("AC", "AC-56.3")]
    public void Every_status_is_recorded_with_the_date_it_needs(WorkRightsStatus status)
    {
        var employee = NewEmployee();
        DateOnly? expiry = WorkRights.RequiresVisaExpiry(status) ? Today.AddDays(30) : null;

        var changed = employee.CorrectRightToWork(status, expiry, Today);

        Assert.Equal((status, expiry), (employee.WorkRightsStatus, employee.VisaExpiryDate));
        Assert.Equal(expiry is null ? ["Status"] : ["Status", "Visa expiry date"], changed);
    }

    [Theory]
    [InlineData(WorkRightsStatus.WorkVisa, null, "visaExpiryDate")]
    [InlineData(WorkRightsStatus.StudentVisa, null, "visaExpiryDate")]
    [InlineData(WorkRightsStatus.NzCitizen, 10, "visaExpiryDate")]
    [InlineData((WorkRightsStatus)99, null, "workRightsStatus")]
    [Trait("AC", "AC-56.3")]
    public void A_status_and_date_that_do_not_fit_are_refused_and_nothing_is_assigned(WorkRightsStatus status, int? days, string field)
    {
        var employee = NewEmployee();

        var refusal = Assert.Throws<DomainException>(() => employee.CorrectRightToWork(status, days is { } d ? Today.AddDays(d) : null, Today));

        Assert.Equal(field, refusal.Error.Field);
        Assert.Null(employee.WorkRightsStatus);
        Assert.Null(employee.VisaExpiryDate);
    }

    [Fact]
    [Trait("AC", "AC-56.4")]
    public void A_past_date_and_the_ten_year_edges_are_accepted()
    {
        foreach (var expiry in new[] { Today.AddDays(-400), Today.AddYears(-10), Today.AddYears(10) })
        {
            var employee = NewEmployee();

            employee.CorrectRightToWork(WorkRightsStatus.WorkVisa, expiry, Today);

            Assert.Equal(expiry, employee.VisaExpiryDate);
        }
    }

    [Theory]
    [InlineData(-10, -1)]
    [InlineData(10, 1)]
    [Trait("AC", "AC-56.4")]
    public void A_date_more_than_ten_years_away_is_refused(int years, int days)
    {
        var employee = NewEmployee();

        var refusal = Assert.Throws<DomainException>(
            () => employee.CorrectRightToWork(WorkRightsStatus.WorkVisa, Today.AddYears(years).AddDays(days), Today));

        Assert.Equal(("visaExpiryDate", "Check the year: the date must be within 10 years of today."), (refusal.Error.Field, refusal.Error.Message));
        Assert.Null(employee.WorkRightsStatus);
    }

    [Fact]
    [Trait("AC", "AC-56.7")]
    public void An_unchanged_pair_changes_nothing_even_when_its_date_is_outside_the_range_by_now()
    {
        var employee = NewEmployee();
        employee.CorrectRightToWork(WorkRightsStatus.WorkVisa, Today, Today);

        var changed = employee.CorrectRightToWork(WorkRightsStatus.WorkVisa, Today, Today.AddYears(20));

        Assert.Empty(changed);
        Assert.Equal(Today, employee.VisaExpiryDate);
    }

    [Fact]
    [Trait("AC", "AC-56.3")]
    [Trait("AC", "AC-56.7")]
    public void A_status_without_expiry_removes_the_date_and_a_renewal_names_the_date_only()
    {
        var employee = NewEmployee();
        employee.CorrectRightToWork(WorkRightsStatus.WorkVisa, Today, Today);

        Assert.Equal(["Visa expiry date"], employee.CorrectRightToWork(WorkRightsStatus.WorkVisa, Today.AddDays(1), Today));
        Assert.Equal(["Status", "Visa expiry date"], employee.CorrectRightToWork(WorkRightsStatus.NzResident, null, Today));
        Assert.Null(employee.VisaExpiryDate);
    }

    [Fact]
    [Trait("AC", "AC-56.4")]
    public void The_portal_step_refuses_a_date_more_than_ten_years_ahead()
    {
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var (candidate, _) = Candidate.Create("Ann Lee", "ann@example.com", "Cook", now);

        var refusal = Assert.Throws<DomainException>(
            () => candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, today.AddYears(10).AddDays(5), now));

        Assert.Equal("visaExpiryDate", refusal.Error.Field);
        Assert.Null(candidate.VisaExpiryDate);
    }

    [Fact]
    [Trait("AC", "AC-56.4")]
    public void Submitting_refuses_a_stored_date_more_than_ten_years_ahead()
    {
        var now = DateTimeOffset.UtcNow;
        var expiry = DateOnly.FromDateTime(now.UtcDateTime).AddYears(12);
        // Saved as if three years later, when the date was still within range.
        var later = now.AddYears(3);
        var (candidate, _) = Candidate.Create("Ann Lee", "ann@example.com", "Cook", later);
        candidate.Fill(later);
        candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, expiry, later);

        Assert.Equal("visaExpiryDate", candidate.FirstMissingField(hasRightToWorkDocument: true, now)?.Field);
    }
}
