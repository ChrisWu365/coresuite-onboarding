using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>Cancelling an offboarding and changing its last day (slice 46).</summary>
public class EmployeeOffboardingCorrectionTests
{
    private static readonly DateOnly Today = new(2027, 4, 10);

    private static Employee New(bool active, DateOnly? start = null)
    {
        var employee = Employee.Create(
            Guid.CreateVersion7(), "Ana Test", "ana@example.com", "Cook",
            new EmployeeProfile(null, null, null, null, null, null, start));
        if (active)
        {
            employee.Activate();
        }

        return employee;
    }

    [Theory]
    [InlineData(true, LifecycleStatus.Active)]
    [InlineData(false, LifecycleStatus.OnboardingInProgress)]
    [Trait("AC", "AC-46.26")]
    public void Cancelling_returns_to_the_status_before_and_clears_the_date_and_notes(bool active, LifecycleStatus before)
    {
        var employee = New(active);
        employee.StartOffboarding(Today.AddDays(-5), "why", Today);
        Assert.Equal(before, employee.StatusBeforeOffboarding);

        var planned = employee.CancelOffboarding();

        Assert.Equal(Today.AddDays(-5), planned);
        Assert.Equal(before, employee.LifecycleStatus);
        Assert.Null(employee.OffboardingDate);
        Assert.Null(employee.OffboardingNotes);
        Assert.Null(employee.StatusBeforeOffboarding);
    }

    [Fact]
    [Trait("AC", "AC-46.26")]
    public void Cancelling_without_a_stored_status_returns_to_active()
    {
        var employee = New(active: true);
        employee.StartOffboarding(Today, null, Today);
        typeof(Employee).GetProperty(nameof(Employee.StatusBeforeOffboarding))!.SetValue(employee, null);

        employee.CancelOffboarding();

        Assert.Equal(LifecycleStatus.Active, employee.LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-46.28")]
    public void Changing_the_last_day_keeps_the_notes_and_returns_the_old_date_and_the_same_date_changes_nothing()
    {
        var employee = New(active: true);
        employee.StartOffboarding(Today, "why", Today);

        Assert.Equal(Today, employee.ChangeLastDay(Today.AddDays(3), Today));
        Assert.Null(employee.ChangeLastDay(Today.AddDays(3), Today));

        Assert.Equal(Today.AddDays(3), employee.OffboardingDate);
        Assert.Equal("why", employee.OffboardingNotes);
        Assert.Equal(LifecycleStatus.OffboardingInProgress, employee.LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-46.28")]
    public void The_last_day_follows_the_date_rule_of_the_start()
    {
        var employee = New(active: true, start: Today.AddDays(-30));
        employee.StartOffboarding(Today, null, Today);

        var exception = Assert.Throws<DomainException>(() => employee.ChangeLastDay(Today.AddDays(-31), Today));

        Assert.Equal("offboarding_before_start", exception.Error.Code);
        Assert.Equal(Today, employee.OffboardingDate);
    }

    [Theory]
    [InlineData("active")]
    [InlineData("inactive")]
    [InlineData("onboarding")]
    [Trait("AC", "AC-46.29")]
    public void Cancelling_and_changing_are_refused_outside_an_offboarding(string status)
    {
        var employee = New(active: status != "onboarding");
        if (status == "inactive")
        {
            employee.StartOffboarding(Today, null, Today);
            employee.CompleteOffboarding();
            Assert.Null(employee.StatusBeforeOffboarding);
        }

        var before = employee.LifecycleStatus;

        var cancel = Assert.Throws<DomainException>(() => employee.CancelOffboarding());
        var change = Assert.Throws<DomainException>(() => employee.ChangeLastDay(Today, Today));

        Assert.Equal("employee_transition_refused", cancel.Error.Code);
        Assert.Equal("employee_transition_refused", change.Error.Code);
        Assert.Equal(before, employee.LifecycleStatus);
    }
}
