using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class EmployeeSiteTests
{
    private static readonly DateOnly Start = new(2027, 3, 1);

    private static readonly DateOnly Today = Start.AddDays(100);

    private static EmployeeSite NewAssignment(string? role = "Cook") =>
        EmployeeSite.Create(Guid.NewGuid(), new Site("Head Office", null), role, Start);

    [Fact]
    public void Create_starts_an_active_assignment_without_an_end_date()
    {
        var employeeId = Guid.NewGuid();
        var site = new Site("Head Office", null);

        var assignment = EmployeeSite.Create(employeeId, site, "  Cook ", Start);

        Assert.NotEqual(Guid.Empty, assignment.Id);
        Assert.Equal(employeeId, assignment.EmployeeId);
        Assert.Equal(site.Id, assignment.SiteId);
        Assert.Equal("Cook", assignment.RoleAtSite);
        Assert.Equal(Start, assignment.StartDate);
        Assert.Null(assignment.EndDate);
        Assert.True(assignment.IsActive);
    }

    [Fact]
    public void A_missing_role_is_stored_as_empty_text()
    {
        Assert.Equal(string.Empty, NewAssignment(null).RoleAtSite);
        Assert.Equal(string.Empty, NewAssignment("   ").RoleAtSite);
    }

    [Fact]
    public void Create_refuses_an_inactive_site()
    {
        var site = new Site("Closed", null);
        site.Deactivate();

        var exception = Assert.Throws<DomainException>(() => EmployeeSite.Create(Guid.NewGuid(), site, null, Start));

        Assert.Equal(EmployeeSite.InactiveSite.Message, exception.Message);
    }

    [Fact]
    public void Create_refuses_a_role_that_is_too_long()
    {
        Assert.Throws<DomainException>(() => NewAssignment(new string('x', EmployeeSite.RoleMaxLength + 1)));
        Assert.Equal(EmployeeSite.RoleMaxLength, NewAssignment(new string('x', EmployeeSite.RoleMaxLength)).RoleAtSite.Length);
    }

    [Fact]
    public void End_sets_the_end_date_and_deactivates()
    {
        var assignment = NewAssignment();

        assignment.End(Start.AddDays(10), Today);

        Assert.Equal(Start.AddDays(10), assignment.EndDate);
        Assert.False(assignment.IsActive);
    }

    [Fact]
    public void End_on_the_start_date_is_allowed()
    {
        var assignment = NewAssignment();

        assignment.End(Start, Today);

        Assert.Equal(Start, assignment.EndDate);
        Assert.False(assignment.IsActive);
    }

    [Fact]
    public void A_second_End_is_refused_and_keeps_the_first_end_date()
    {
        var assignment = NewAssignment();
        assignment.End(Start.AddDays(5), Today);

        var exception = Assert.Throws<DomainException>(() => assignment.End(Start.AddDays(9), Today));

        Assert.Equal(EmployeeSite.AlreadyEnded.Message, exception.Message);
        Assert.Equal(Start.AddDays(5), assignment.EndDate);
    }

    [Fact]
    public void End_before_the_start_date_is_refused_and_changes_nothing()
    {
        var assignment = NewAssignment();

        var exception = Assert.Throws<DomainException>(() => assignment.End(Start.AddDays(-1), Today));

        Assert.Equal(EmployeeSite.EndBeforeStart.Message, exception.Message);
        Assert.Null(assignment.EndDate);
        Assert.True(assignment.IsActive);
    }
}
