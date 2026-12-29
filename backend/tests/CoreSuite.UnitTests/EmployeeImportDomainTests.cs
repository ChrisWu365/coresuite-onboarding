using System.Reflection;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.UnitTests;

public class EmployeeImportDomainTests
{
    private static readonly DateOnly Today = new(2026, 12, 29);

    private static EmployeeProfile Starting(DateOnly? startDate) => new(null, null, null, null, null, null, startDate);

    private static Employee Imported(DateOnly? startDate) =>
        Employee.Import("Ana Ng", "ana@example.com", "Labourer", Starting(startDate), Today);

    [Theory]
    [InlineData(0)]
    [InlineData(-4000)]
    [Trait("AC", "AC-54.25")]
    public void An_imported_employee_is_active_and_has_no_candidate(int daysFromToday)
    {
        var employee = Imported(Today.AddDays(daysFromToday));

        Assert.Equal(LifecycleStatus.Active, employee.LifecycleStatus);
        Assert.Null(employee.CandidateId);
        Assert.NotEqual(Guid.Empty, employee.Id);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    [Trait("AC", "AC-54.7")]
    public void A_person_who_has_not_started_is_not_imported(int? daysFromToday)
    {
        var refused = Assert.Throws<DomainException>(() => Imported(daysFromToday is { } days ? Today.AddDays(days) : null));

        Assert.Equal(("import_not_started", "startDate"), (refused.Error.Code, refused.Error.Field));
    }

    [Fact]
    [Trait("AC", "AC-54.25")]
    public void Activation_and_import_cannot_stand_in_for_each_other()
    {
        var fromCandidate = Employee.Create(Guid.NewGuid(), "Ana Ng", "ana@example.com", "Labourer");
        var withoutCandidate = (Employee)Activator.CreateInstance(typeof(Employee), nonPublic: true)!;

        Assert.True(Can(fromCandidate, "Activate"));
        Assert.False(Can(fromCandidate, "Import"));
        Assert.True(Can(withoutCandidate, "Import"));
        Assert.False(Can(withoutCandidate, "Activate"));
        Assert.Throws<DomainException>(withoutCandidate.Activate);
    }

    // The import trigger has no public method of its own on an existing employee, so the machine is asked directly.
    private static bool Can(Employee employee, string trigger)
    {
        var property = typeof(Employee).GetProperty("Machine", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var machine = property.GetValue(employee)!;
        var triggerType = property.PropertyType.GetGenericArguments()[1];
        var canFire = property.PropertyType.GetMethod(
            nameof(StateMachine<int, int>.CanFire), [triggerType])!;
        return (bool)canFire.Invoke(machine, [Enum.Parse(triggerType, trigger)])!;
    }
}
