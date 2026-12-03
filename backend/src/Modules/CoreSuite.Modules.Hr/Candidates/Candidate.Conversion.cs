using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// What happens to a candidate after it has submitted that is not a status change: documents an administrator
/// adds, and the conversion to an employee that closes the record.
/// </summary>
public sealed partial class Candidate
{
    /// <summary>Throws unless an administrator may add a document: from submission until conversion.</summary>
    public void EnsureAcceptsAdminDocuments()
    {
        // While the candidate can still edit, the documents are theirs to upload and replace through the link.
        if (IsEditableByCandidate)
        {
            throw new DomainException($"Documents can be added only after the candidate has submitted; the candidate is {Status}.");
        }

        // Once converted, the documents belong to the employee and the candidate record is closed.
        if (ConvertedEmployeeId is not null)
        {
            throw new DomainException("The candidate has been converted to an employee; documents can no longer be added here.");
        }
    }

    /// <summary>
    /// Creates the employee of this candidate and remembers it. Not a status change: the candidate stays
    /// <see cref="CandidateStatus.Approved"/>. The caller saves the returned employee together with this candidate.
    /// </summary>
    public Employee ConvertToEmployee()
    {
        if (Status != CandidateStatus.Approved)
        {
            throw new DomainException($"Only an approved candidate can be converted to an employee; the candidate is {Status}.");
        }

        // One employee per candidate: a second one would duplicate the person and split their documents.
        if (ConvertedEmployeeId is not null)
        {
            throw new DomainException(AlreadyConverted);
        }

        // The employee gets its own copy of the six fields; the candidate keeps the originals. No start date yet.
        var profile = new EmployeeProfile(
            DateOfBirth, Phone, Address, EmergencyContactName, EmergencyContactPhone, EmergencyContactRelationship, StartDate: null);
        var employee = Employee.Create(Id, FullName, Email, PositionTitle, profile);
        ConvertedEmployeeId = employee.Id;
        return employee;
    }
}
