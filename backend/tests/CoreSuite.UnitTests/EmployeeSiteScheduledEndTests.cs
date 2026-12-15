using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>Scheduled ends: an assignment stays open through its end date and is closed only by a later write.</summary>
public class EmployeeSiteScheduledEndTests
{
    private static readonly DateOnly Start = new(2027, 3, 1);

    private static readonly DateOnly Today = new(2027, 4, 10);

    private static EmployeeSite NewAssignment() => EmployeeSite.Create(Guid.NewGuid(), new Site("Head Office", null), "Cook", Start);

    [Fact]
    [Trait("AC", "AC-26.10")]
    public void End_with_a_future_date_keeps_the_assignment_open_with_the_scheduled_end()
    {
        var assignment = NewAssignment();

        assignment.End(Today.AddDays(7), Today);

        Assert.Equal(Today.AddDays(7), assignment.EndDate);
        Assert.True(assignment.IsActive);
    }

    [Fact]
    [Trait("AC", "AC-26.10")]
    public void End_on_today_keeps_the_assignment_open_through_today()
    {
        var assignment = NewAssignment();

        assignment.End(Today, Today);

        Assert.True(assignment.IsActive);
        Assert.True(assignment.IsActiveOn(Today));
        Assert.False(assignment.IsActiveOn(Today.AddDays(1)));
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    public void End_with_yesterday_closes_the_assignment()
    {
        var assignment = NewAssignment();

        assignment.End(Today.AddDays(-1), Today);

        Assert.False(assignment.IsActive);
        Assert.Equal(Today.AddDays(-1), assignment.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.12")]
    public void Ending_again_before_the_scheduled_end_has_passed_replaces_it_with_an_earlier_or_a_later_date()
    {
        var assignment = NewAssignment();
        assignment.End(Today.AddDays(7), Today);

        assignment.End(Today.AddDays(2), Today);
        Assert.Equal(Today.AddDays(2), assignment.EndDate);
        assignment.End(Today.AddDays(30), Today);

        Assert.Equal(Today.AddDays(30), assignment.EndDate);
        Assert.True(assignment.IsActive);
    }

    [Fact]
    [Trait("AC", "AC-26.12")]
    public void Ending_again_with_a_past_date_closes_it_on_that_date()
    {
        var assignment = NewAssignment();
        assignment.End(Today.AddDays(7), Today);

        assignment.End(Today.AddDays(-3), Today);

        Assert.False(assignment.IsActive);
        Assert.Equal(Today.AddDays(-3), assignment.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.13")]
    public void An_end_before_the_start_is_refused_for_a_future_start_too()
    {
        var assignment = EmployeeSite.Create(Guid.NewGuid(), new Site("Head Office", null), null, Today.AddDays(20));

        var exception = Assert.Throws<DomainException>(() => assignment.End(Today.AddDays(19), Today));

        Assert.Equal(EmployeeSite.EndBeforeStart.Message, exception.Message);
        Assert.Null(assignment.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    public void End_on_a_row_whose_scheduled_end_has_passed_is_refused_as_already_ended()
    {
        var assignment = NewAssignment();
        assignment.End(Today, Today);

        var exception = Assert.Throws<DomainException>(() => assignment.End(Today.AddDays(5), Today.AddDays(1)));

        Assert.Equal(EmployeeSite.AlreadyEnded.Message, exception.Message);
        Assert.Equal(Today, assignment.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    public void CloseIfLapsed_closes_only_after_the_end_date_has_passed()
    {
        var assignment = NewAssignment();
        assignment.End(Today, Today);

        Assert.False(assignment.CloseIfLapsed(Today));
        Assert.True(assignment.IsActive);
        Assert.True(assignment.CloseIfLapsed(Today.AddDays(1)));
        Assert.False(assignment.IsActive);
        Assert.Equal(Today, assignment.EndDate);
        Assert.False(assignment.CloseIfLapsed(Today.AddDays(2)));
    }

    [Fact]
    [Trait("AC", "AC-26.11")]
    public void CloseIfLapsed_leaves_an_open_assignment_without_an_end_date_alone()
    {
        var assignment = NewAssignment();

        Assert.False(assignment.CloseIfLapsed(Today));
        Assert.True(assignment.IsActive);
        Assert.Null(assignment.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.14")]
    public void Close_keeps_a_scheduled_end_that_is_earlier_than_the_given_date()
    {
        var assignment = NewAssignment();
        assignment.End(Today.AddDays(3), Today);

        assignment.Close(Today.AddDays(10));

        Assert.False(assignment.IsActive);
        Assert.Equal(Today.AddDays(3), assignment.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.14")]
    public void Close_brings_a_later_scheduled_end_forward_to_the_given_date()
    {
        var assignment = NewAssignment();
        assignment.End(Today.AddDays(30), Today);

        assignment.Close(Today.AddDays(10));

        Assert.False(assignment.IsActive);
        Assert.Equal(Today.AddDays(10), assignment.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.14")]
    public void Close_without_a_scheduled_end_uses_the_given_date()
    {
        var assignment = NewAssignment();

        assignment.Close(Today);

        Assert.Equal(Today, assignment.EndDate);
        Assert.False(assignment.IsActive);
    }

    [Fact]
    [Trait("AC", "AC-26.14")]
    public void Close_never_ends_before_the_start_date()
    {
        var assignment = NewAssignment();

        assignment.Close(Start.AddDays(-5));

        Assert.Equal(Start, assignment.EndDate);
        Assert.False(assignment.IsActive);
    }

    [Fact]
    public void Close_on_a_closed_row_is_refused_and_keeps_its_end_date()
    {
        var assignment = NewAssignment();
        assignment.Close(Today);

        var exception = Assert.Throws<DomainException>(() => assignment.Close(Today.AddDays(-1)));

        Assert.Equal(EmployeeSite.AlreadyEnded.Message, exception.Message);
        Assert.Equal(Today, assignment.EndDate);
    }

    [Theory]
    [InlineData(true, null, 0, true)]
    [InlineData(true, 0, 0, true)]
    [InlineData(true, -1, 0, false)]
    [InlineData(true, 5, 0, true)]
    [InlineData(false, -10, 0, false)]
    [Trait("AC", "AC-26.11")]
    public void ActiveOn_is_the_flag_and_an_end_date_not_yet_passed(bool isActive, int? endOffset, int dayOffset, bool expected)
    {
        var assignment = NewAssignment();
        if (endOffset is { } offset)
        {
            // A closed row is made through Close; an open row with a passed end is the stored state of a lapsed schedule.
            assignment.End(Today.AddDays(offset), offset < 0 ? Today.AddDays(offset) : Today);
        }

        if (!isActive)
        {
            assignment.Close(Today.AddDays(-10));
        }

        var day = Today.AddDays(dayOffset);

        Assert.Equal(expected, assignment.IsActiveOn(day));
        Assert.Equal(expected, EmployeeSite.ActiveOn(day).Compile()(assignment));
    }
}
