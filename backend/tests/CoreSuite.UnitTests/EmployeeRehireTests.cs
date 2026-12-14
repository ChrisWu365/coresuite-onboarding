using CoreSuite.Modules.Hr.Employees;

namespace CoreSuite.UnitTests;

/// <summary>The entity rule of a rehire: a new employment continues another employee record.</summary>
public class EmployeeRehireTests
{
    private static Employee NewEmployee() => Employee.Create(Guid.CreateVersion7(), "Jane Doe", "jane@example.com", "Site Manager");

    [Fact]
    [Trait("AC", "AC-26.3")]
    public void Continuing_an_employment_remembers_the_earlier_record()
    {
        var employee = NewEmployee();
        var former = Guid.CreateVersion7();

        employee.ContinueEmployment(former);

        Assert.Equal(former, employee.PreviousEmployeeId);
    }

    [Fact]
    [Trait("AC", "AC-26.3")]
    public void A_new_employee_continues_nothing()
    {
        Assert.Null(NewEmployee().PreviousEmployeeId);
    }

    [Fact]
    [Trait("AC", "AC-26.3")]
    public void An_employment_cannot_continue_no_record_or_itself()
    {
        var employee = NewEmployee();

        Assert.Throws<ArgumentException>(() => employee.ContinueEmployment(Guid.Empty));
        Assert.Throws<ArgumentException>(() => employee.ContinueEmployment(employee.Id));
        Assert.Null(employee.PreviousEmployeeId);
    }
}
