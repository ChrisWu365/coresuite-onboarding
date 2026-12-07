using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.CandidateTransitionTests;

namespace CoreSuite.UnitTests;

/// <summary>The entity rules of the conversion: the candidate's guard, the employee it creates, the document hand-over.</summary>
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

    [Theory]
    [InlineData(CandidateStatus.ContractReady)]
    [InlineData(CandidateStatus.ContractSigned)]
    [InlineData(CandidateStatus.ReadyForActivation)]
    [Trait("AC", "AC-13.23")]
    [Trait("AC", "AC-14.11")]
    public void Converting_a_candidate_creates_an_onboarding_employee_with_its_identity_and_activates_the_candidate(CandidateStatus status)
    {
        var candidate = InStatus(status);

        var employee = candidate.ConvertToEmployee();

        Assert.Equal(7, employee.Id.Version);
        Assert.Equal(candidate.Id, employee.CandidateId);
        Assert.Equal("Jane Doe", employee.FullName);
        Assert.Equal("jane@example.com", employee.Email);
        Assert.Equal("Site Manager", employee.PositionTitle);
        Assert.Equal(LifecycleStatus.OnboardingInProgress, employee.LifecycleStatus);
        Assert.Equal(employee.Id, candidate.ConvertedEmployeeId);
        Assert.Equal(CandidateStatus.Active, candidate.Status);
    }

    [Theory]
    [InlineData(CandidateStatus.Invited)]
    [InlineData(CandidateStatus.DetailsSubmitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.Active)]
    [InlineData(CandidateStatus.Rejected)]
    [Trait("AC", "AC-13.23")]
    public void A_candidate_with_no_agreement_out_and_not_ready_for_activation_cannot_be_converted(CandidateStatus status)
    {
        var candidate = InStatus(status);

        var exception = Assert.Throws<DomainException>(() => candidate.ConvertToEmployee());

        Assert.Equal($"'Convert' is not allowed while the candidate is {status}.", exception.Message);
        Assert.Null(candidate.ConvertedEmployeeId);
        Assert.Equal(status, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-13.23")]
    public void A_candidate_is_converted_only_once()
    {
        var candidate = InStatus(CandidateStatus.ReadyForActivation);
        var employee = candidate.ConvertToEmployee();

        var exception = Assert.Throws<DomainException>(() => candidate.ConvertToEmployee());

        Assert.Equal("The candidate has already been converted to an employee.", exception.Message);
        Assert.Equal(employee.Id, candidate.ConvertedEmployeeId);
    }

    [Fact]
    public void A_converted_candidate_no_longer_accepts_admin_documents()
    {
        var candidate = InStatus(CandidateStatus.ReadyForActivation);
        candidate.ConvertToEmployee();

        var exception = Assert.Throws<DomainException>(candidate.EnsureAcceptsAdminDocuments);

        Assert.Equal("The candidate has been converted to an employee; documents can no longer be added here.", exception.Message);
    }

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
