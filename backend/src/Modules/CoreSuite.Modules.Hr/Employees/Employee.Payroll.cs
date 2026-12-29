using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// The payroll and right-to-work details a candidate hands over at activation. Copied once; the payroll details are
/// read-only afterwards, the right to work is corrected with <see cref="Employee.CorrectRightToWork"/>. The IRD number and bank account are encrypted at rest.
/// </summary>
public sealed record EmployeePayroll(
    string? IrdNumber,
    string? TaxCode,
    KiwiSaverStatus? KiwiSaverStatus,
    decimal? KiwiSaverRate,
    string? BankAccount,
    WorkRightsStatus? WorkRightsStatus,
    DateOnly? VisaExpiryDate);

public sealed partial class Employee
{
    /// <summary>The 9-digit IRD number copied from the candidate at activation; encrypted at rest, read-only afterwards.</summary>
    public string? IrdNumber { get; private set; }

    /// <summary>The bank account (<c>BB-BBBB-AAAAAAA-SSS</c>) copied from the candidate at activation; encrypted at rest.</summary>
    public string? BankAccount { get; private set; }

    public string? TaxCode { get; private set; }

    public KiwiSaverStatus? KiwiSaverStatus { get; private set; }

    public decimal? KiwiSaverRate { get; private set; }

    public WorkRightsStatus? WorkRightsStatus { get; private set; }

    public DateOnly? VisaExpiryDate { get; private set; }

    /// <summary>
    /// HR records or corrects the right to work, in any lifecycle status. Returns the names of the fields that changed (none
    /// when the pair is the stored one). Nothing is assigned on a refusal.
    /// </summary>
    public IReadOnlyList<string> CorrectRightToWork(WorkRightsStatus status, DateOnly? visaExpiryDate, DateOnly today)
    {
        if (!Enum.IsDefined(status))
        {
            throw new DomainException(Candidate.BadValue("workRightsStatus"));
        }

        if (WorkRights.CheckPair(status, visaExpiryDate) is { } mismatch)
        {
            throw new DomainException(mismatch);
        }

        // Compared before the range check: a date stored years ago stays savable unchanged.
        if (status == WorkRightsStatus && visaExpiryDate == VisaExpiryDate)
        {
            return [];
        }

        if (visaExpiryDate is { } expiry && !WorkRights.IsPlausibleExpiry(expiry, today))
        {
            throw new DomainException(WorkRights.ImplausibleExpiry);
        }

        List<string> changed = [];
        if (status != WorkRightsStatus)
        {
            changed.Add("Status");
        }

        if (visaExpiryDate != VisaExpiryDate)
        {
            changed.Add("Visa expiry date");
        }

        WorkRightsStatus = status;
        VisaExpiryDate = visaExpiryDate;
        return changed;
    }

    private void ApplyPayroll(EmployeePayroll? payroll)
    {
        if (payroll is null)
        {
            return;
        }

        IrdNumber = payroll.IrdNumber;
        TaxCode = payroll.TaxCode;
        KiwiSaverStatus = payroll.KiwiSaverStatus;
        KiwiSaverRate = payroll.KiwiSaverRate;
        BankAccount = payroll.BankAccount;
        WorkRightsStatus = payroll.WorkRightsStatus;
        VisaExpiryDate = payroll.VisaExpiryDate;
    }
}
