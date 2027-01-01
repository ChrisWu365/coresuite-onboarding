using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>
/// What happens to a candidate after it has submitted that is not a status change: documents an administrator
/// adds, and the activation that turns it into an employee and closes the record.
/// </summary>
public sealed partial class Candidate
{
    /// <summary>The visa lapsed before the day of the activation: the worker may not be activated (409 <c>right_to_work_expired</c>).</summary>
    public static readonly Error RightToWorkExpired = new(
        ErrorKind.Conflict, "right_to_work_expired", "The right to work has expired: the visa expiry date is in the past.");

    /// <summary>Throws unless an administrator may add a document: from submission until activation.</summary>
    public void EnsureAcceptsAdminDocuments()
    {
        // While the candidate can still edit, the documents are theirs to upload and replace through the link.
        if (IsEditableByCandidate)
        {
            throw new DomainException($"Documents can be added only after the candidate has submitted; the status is \"{TransitionRefusal.InWords(Status)}\".");
        }

        // Once activated, the documents belong to the employee and the candidate record is closed.
        if (ConvertedEmployeeId is not null)
        {
            throw new DomainException("The candidate has been converted to an employee; documents can no longer be added here.");
        }
    }

    /// <summary>
    /// The entity's own rules of an activation in their order (converted already, status, visa): why this candidate cannot be
    /// activated on <paramref name="today"/>, or null. The activation throws it and the bulk check names it.
    /// </summary>
    public Error? ActivationRefusal(DateOnly today)
    {
        // One employee per candidate: a second one would duplicate the person and split their documents. Checked
        // first because an activated candidate is Active, which would otherwise be reported as the wrong status.
        if (ConvertedEmployeeId is not null)
        {
            return AlreadyConverted;
        }

        if (!Machine.CanFire(CandidateTrigger.Activate))
        {
            return InvalidTransition(Status, CandidateTrigger.Activate).Error;
        }

        // Checked against the stored date, not the wizard's: a visa can lapse between the submission and the activation.
        return WorkRights.VisaExpiredOn(VisaExpiryDate, today) ? RightToWorkExpired : null;
    }

    /// <summary>
    /// Creates the employee of this candidate already <see cref="LifecycleStatus.Active"/>, remembers it and makes the
    /// candidate <see cref="CandidateStatus.Active"/>: <see cref="CandidateStatus.ReadyForActivation"/> is the only way in.
    /// The employee gets its own copy of the six profile fields, the start date and the payroll and right-to-work details; the
    /// candidate keeps the originals. The caller saves the returned employee together with this candidate.
    /// <paramref name="today"/> is the New Zealand day, against which the visa is checked.
    /// </summary>
    public Employee Activate(DateOnly today)
    {
        if (ActivationRefusal(today) is { } refusal)
        {
            throw new DomainException(refusal);
        }

        var profile = new EmployeeProfile(
            DateOfBirth, Phone, Address, EmergencyContactName, EmergencyContactPhone, EmergencyContactRelationship, StartDate);
        var payroll = new EmployeePayroll(IrdNumber, TaxCode, KiwiSaverStatus, KiwiSaverRate, BankAccount, WorkRightsStatus, VisaExpiryDate);
        var employee = Employee.Create(Id, FullName, Email, PositionTitle, profile, payroll);
        employee.Activate();
        ConvertedEmployeeId = employee.Id;
        Machine.Fire(CandidateTrigger.Activate);
        return employee;
    }
}
