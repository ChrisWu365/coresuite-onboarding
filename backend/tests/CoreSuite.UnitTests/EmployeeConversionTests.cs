using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;

namespace CoreSuite.UnitTests;

/// <summary>The entity rules of the employee a candidate becomes: what it is created from, and the document hand-over.</summary>
public class EmployeeConversionTests
{
    private static Document NewDocument(Guid? candidateId) => new()
    {
        DocumentTypeId = DocumentTypeIds.IdDocs,
        CandidateId = candidateId,
        OriginalFileName = "passport.pdf",
        ContentType = "application/pdf",
        SizeBytes = 10,
        StorageKey = "2026/12/key",
    };

    [Fact]
    public void Creating_an_employee_trims_its_values()
    {
        var candidateId = Guid.CreateVersion7();

        var employee = Employee.Create(candidateId, "  Jane Doe ", " jane@example.com ", " Site Manager  ");

        Assert.NotEqual(Guid.Empty, employee.Id);
        Assert.NotEqual(candidateId, employee.Id);
        Assert.Equal(candidateId, employee.CandidateId);
        Assert.Equal("Jane Doe", employee.FullName);
        Assert.Equal("jane@example.com", employee.Email);
        Assert.Equal("Site Manager", employee.PositionTitle);
    }

    [Theory]
    [InlineData("", "jane@example.com", "Site Manager")]
    [InlineData("Jane Doe", "  ", "Site Manager")]
    [InlineData("Jane Doe", "jane@example.com", "")]
    public void Creating_an_employee_requires_every_value(string fullName, string email, string positionTitle)
    {
        Assert.Throws<ArgumentException>(() => Employee.Create(Guid.CreateVersion7(), fullName, email, positionTitle));
    }

    [Fact]
    public void Creating_an_employee_refuses_values_that_do_not_fit_and_an_empty_candidate_id()
    {
        var id = Guid.CreateVersion7();
        var name = new string('n', Employee.NameMaxLength + 1);
        var email = new string('e', Employee.EmailMaxLength + 1);
        var title = new string('t', Employee.PositionTitleMaxLength + 1);

        Assert.Throws<ArgumentException>(() => Employee.Create(id, name, "jane@example.com", "Site Manager"));
        Assert.Throws<ArgumentException>(() => Employee.Create(id, "Jane Doe", email, "Site Manager"));
        Assert.Throws<ArgumentException>(() => Employee.Create(id, "Jane Doe", "jane@example.com", title));
        Assert.Throws<ArgumentException>(() => Employee.Create(Guid.Empty, "Jane Doe", "jane@example.com", "Site Manager"));
        Assert.Equal(Employee.NameMaxLength, Employee.Create(id, name[1..], "jane@example.com", "Site Manager").FullName.Length);
    }

    [Fact]
    public void Assigning_a_document_to_an_employee_keeps_its_candidate()
    {
        var candidateId = Guid.CreateVersion7();
        var employeeId = Guid.CreateVersion7();
        var document = NewDocument(candidateId);

        document.AssignToEmployee(employeeId);
        // Assigning the same employee again changes nothing.
        document.AssignToEmployee(employeeId);

        Assert.Equal(employeeId, document.EmployeeId);
        Assert.Equal(candidateId, document.CandidateId);
    }

    [Fact]
    public void A_document_cannot_be_assigned_to_no_employee_or_moved_to_another_one()
    {
        var employeeId = Guid.CreateVersion7();
        var document = NewDocument(Guid.CreateVersion7());
        Assert.Throws<ArgumentException>(() => document.AssignToEmployee(Guid.Empty));
        Assert.Null(document.EmployeeId);
        document.AssignToEmployee(employeeId);

        Assert.Throws<InvalidOperationException>(() => document.AssignToEmployee(Guid.CreateVersion7()));

        Assert.Equal(employeeId, document.EmployeeId);
    }
}
