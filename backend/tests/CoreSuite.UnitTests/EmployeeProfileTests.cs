using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

/// <summary>The profile of an employee: what <c>Create</c> copies and what <c>UpdateProfile</c> replaces.</summary>
public class EmployeeProfileTests
{
    private static readonly EmployeeProfile Full = new(
        new DateOnly(1990, 5, 17), "021 555 0100", "1 Queen Street", "Alex Doe", "021 555 0199", "Partner", new DateOnly(2027, 1, 4));

    private static Employee NewEmployee(EmployeeProfile? profile = null) =>
        Employee.Create(Guid.CreateVersion7(), "Jane Doe", "jane@example.com", "Site Manager", profile);

    [Fact]
    public void Create_copies_the_profile_and_trims_the_text()
    {
        var profile = Full with { Phone = "  021 555 0100 ", Address = " 1 Queen Street  ", EmergencyContactName = " Alex Doe " };

        var employee = NewEmployee(profile);

        Assert.Equal(new DateOnly(1990, 5, 17), employee.DateOfBirth);
        Assert.Equal("021 555 0100", employee.Phone);
        Assert.Equal("1 Queen Street", employee.Address);
        Assert.Equal("Alex Doe", employee.EmergencyContactName);
        Assert.Equal("021 555 0199", employee.EmergencyContactPhone);
        Assert.Equal("Partner", employee.EmergencyContactRelationship);
        Assert.Equal(new DateOnly(2027, 1, 4), employee.StartDate);
    }

    [Fact]
    public void Create_without_a_profile_leaves_every_optional_field_empty()
    {
        var employee = NewEmployee();

        Assert.Null(employee.DateOfBirth);
        Assert.Null(employee.Phone);
        Assert.Null(employee.Address);
        Assert.Null(employee.EmergencyContactName);
        Assert.Null(employee.EmergencyContactPhone);
        Assert.Null(employee.EmergencyContactRelationship);
        Assert.Null(employee.StartDate);
    }

    [Fact]
    public void Activating_a_candidate_copies_its_six_personal_fields_and_its_start_date()
    {
        var candidate = InStatus(CandidateStatus.ReadyForActivation);

        var employee = candidate.Activate(WorkCalendar.Today(CandidateTransitionTests.Now));

        Assert.Equal(candidate.DateOfBirth, employee.DateOfBirth);
        Assert.Equal(candidate.Phone, employee.Phone);
        Assert.Equal(candidate.Address, employee.Address);
        Assert.Equal(candidate.EmergencyContactName, employee.EmergencyContactName);
        Assert.Equal(candidate.EmergencyContactPhone, employee.EmergencyContactPhone);
        Assert.Equal(candidate.EmergencyContactRelationship, employee.EmergencyContactRelationship);
        Assert.NotNull(employee.DateOfBirth);
        Assert.Equal(new DateOnly(2026, 12, 20), employee.StartDate);
    }

    [Fact]
    public void UpdateProfile_replaces_every_value_and_trims_the_text()
    {
        var employee = NewEmployee(Full);

        employee.UpdateProfile(
            "  Janet Doe ", " janet@example.com ", " Director ",
            new EmployeeProfile(new DateOnly(1985, 1, 2), " 09 123 4567 ", " 2 King Street ", " Sam ", " 022 1 ", " Sibling ", new DateOnly(2027, 2, 1)));

        Assert.Equal("Janet Doe", employee.FullName);
        Assert.Equal("janet@example.com", employee.Email);
        Assert.Equal("Director", employee.PositionTitle);
        Assert.Equal(new DateOnly(1985, 1, 2), employee.DateOfBirth);
        Assert.Equal("09 123 4567", employee.Phone);
        Assert.Equal("2 King Street", employee.Address);
        Assert.Equal("Sam", employee.EmergencyContactName);
        Assert.Equal("022 1", employee.EmergencyContactPhone);
        Assert.Equal("Sibling", employee.EmergencyContactRelationship);
        Assert.Equal(new DateOnly(2027, 2, 1), employee.StartDate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdateProfile_clears_an_optional_field_that_is_null_or_blank(string? blank)
    {
        var employee = NewEmployee(Full);

        employee.UpdateProfile("Jane Doe", "jane@example.com", "Site Manager", new EmployeeProfile(null, blank, blank, blank, blank, blank, null));

        Assert.Null(employee.DateOfBirth);
        Assert.Null(employee.Phone);
        Assert.Null(employee.Address);
        Assert.Null(employee.EmergencyContactName);
        Assert.Null(employee.EmergencyContactPhone);
        Assert.Null(employee.EmergencyContactRelationship);
        Assert.Null(employee.StartDate);
    }

    [Theory]
    [InlineData("", "jane@example.com", "Site Manager")]
    [InlineData("Jane Doe", "  ", "Site Manager")]
    [InlineData("Jane Doe", "jane@example.com", "")]
    public void UpdateProfile_requires_name_email_and_position(string fullName, string email, string positionTitle)
    {
        var employee = NewEmployee(Full);

        Assert.Throws<ArgumentException>(() => employee.UpdateProfile(fullName, email, positionTitle, Full));
    }

    [Theory]
    [InlineData("Phone", 51)]
    [InlineData("Address", 501)]
    [InlineData("EmergencyContactName", 201)]
    [InlineData("EmergencyContactPhone", 51)]
    [InlineData("EmergencyContactRelationship", 101)]
    public void UpdateProfile_refuses_an_optional_text_that_does_not_fit_and_changes_nothing(string field, int length)
    {
        var employee = NewEmployee(Full);
        var tooLong = new string('x', length);
        var profile = field switch
        {
            "Phone" => Full with { Phone = tooLong },
            "Address" => Full with { Address = tooLong },
            "EmergencyContactName" => Full with { EmergencyContactName = tooLong },
            "EmergencyContactPhone" => Full with { EmergencyContactPhone = tooLong },
            _ => Full with { EmergencyContactRelationship = tooLong },
        };

        Assert.Throws<DomainException>(() => employee.UpdateProfile("Janet Doe", "janet@example.com", "Director", profile));

        // A refused update is all or nothing.
        Assert.Equal("Jane Doe", employee.FullName);
        Assert.Equal("jane@example.com", employee.Email);
        Assert.Equal("Site Manager", employee.PositionTitle);
        Assert.Equal(Full.Phone, employee.Phone);
        Assert.Equal(Full.Address, employee.Address);
        Assert.Equal(Full.EmergencyContactName, employee.EmergencyContactName);
        Assert.Equal(Full.EmergencyContactPhone, employee.EmergencyContactPhone);
        Assert.Equal(Full.EmergencyContactRelationship, employee.EmergencyContactRelationship);
    }

    [Fact]
    public void UpdateProfile_accepts_the_longest_values_that_fit()
    {
        var employee = NewEmployee();

        employee.UpdateProfile(
            new string('n', Employee.NameMaxLength), new string('e', Employee.EmailMaxLength), new string('t', Employee.PositionTitleMaxLength),
            new EmployeeProfile(
                null, new string('p', Employee.PhoneMaxLength), new string('a', Employee.AddressMaxLength),
                new string('c', Employee.NameMaxLength), new string('q', Employee.PhoneMaxLength), new string('r', Employee.RelationshipMaxLength), null));

        Assert.Equal(Employee.AddressMaxLength, employee.Address!.Length);
        Assert.Equal(Employee.RelationshipMaxLength, employee.EmergencyContactRelationship!.Length);
    }
}
