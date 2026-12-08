using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// The payroll and right-to-work details a candidate hands over at activation. Copied once and read-only afterwards
/// (editing them is out of scope); the IRD number and bank account are encrypted at rest.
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
