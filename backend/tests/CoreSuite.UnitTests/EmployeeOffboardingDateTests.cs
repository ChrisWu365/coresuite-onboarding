using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>The offboarding date cannot lie before a start date that has been reached.</summary>
public class EmployeeOffboardingDateTests
{
    private static readonly DateOnly Today = new(2027, 4, 10);

    private static Employee EmployeeStarting(DateOnly? start) =>
        Employee.Create(
            Guid.CreateVersion7(), "Ana Test", "ana@example.com", "Cook",
            new EmployeeProfile(null, null, null, null, null, null, start));

    [Fact]
    [Trait("AC", "AC-26.16")]
    public void A_date_before_a_start_date_that_has_been_reached_is_refused_and_changes_nothing()
    {
        var employee = EmployeeStarting(Today.AddDays(-30));

        var exception = Assert.Throws<DomainException>(() => employee.StartOffboarding(Today.AddDays(-31), "n", Today));

        Assert.Equal("offboarding_before_start", exception.Error.Code);
        Assert.Equal(ErrorKind.Validation, exception.Error.Kind);
        Assert.Equal("offboardingDate", exception.Error.Field);
        Assert.Equal(LifecycleStatus.OnboardingInProgress, employee.LifecycleStatus);
        Assert.Null(employee.OffboardingDate);
    }

    [Fact]
    [Trait("AC", "AC-26.16")]
    public void A_start_date_of_today_has_been_reached_and_a_date_on_the_start_date_is_allowed()
    {
        var refused = EmployeeStarting(Today);
        var allowed = EmployeeStarting(Today);

        Assert.Throws<DomainException>(() => refused.StartOffboarding(Today.AddDays(-1), null, Today));
        allowed.StartOffboarding(Today, null, Today);

        Assert.Equal(LifecycleStatus.OffboardingInProgress, allowed.LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-26.17")]
    public void A_start_date_after_today_or_no_start_date_accepts_any_date()
    {
        var withdrawing = EmployeeStarting(Today.AddDays(1));
        var undated = EmployeeStarting(null);

        withdrawing.StartOffboarding(Today.AddDays(-400), null, Today);
        undated.StartOffboarding(Today.AddDays(-400), null, Today);

        Assert.Equal(Today.AddDays(-400), withdrawing.OffboardingDate);
        Assert.Equal(Today.AddDays(-400), undated.OffboardingDate);
    }

    [Fact]
    [Trait("AC", "AC-26.16")]
    public void A_refused_transition_keeps_its_own_error_instead_of_the_date_error()
    {
        var employee = EmployeeStarting(Today.AddDays(-30));
        employee.StartOffboarding(Today, null, Today);

        var exception = Assert.Throws<DomainException>(() => employee.StartOffboarding(Today.AddDays(-31), null, Today));

        Assert.Equal("employee_transition_refused", exception.Error.Code);
    }
}
