using System.Globalization;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.HsDocuments;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// What an <c>OnboardingInProgress</c> employee still lacks before activation (AC-06.1, AC-06.2). Pure: the caller
/// reads the inputs under the employee's row lock, so the verdict and the transition see the same data.
/// </summary>
public static class ActivationReadiness
{
    public const string NoSignedContract = "No signed contract";

    /// <summary>
    /// The unmet items in a fixed order: a missing signed contract first, then the pending acknowledgements.
    /// <paramref name="currentMandatoryAckStatuses"/> holds only rows of the current version of an active mandatory
    /// document (AC-06.5): older versions, optional and inactive documents never reach this function.
    /// </summary>
    public static IReadOnlyList<string> Evaluate(
        IEnumerable<ContractStatus> contractStatuses, IEnumerable<HsAcknowledgementStatus> currentMandatoryAckStatuses)
    {
        ArgumentNullException.ThrowIfNull(contractStatuses);
        ArgumentNullException.ThrowIfNull(currentMandatoryAckStatuses);

        var unmet = new List<string>();
        if (!contractStatuses.Contains(ContractStatus.Signed))
        {
            unmet.Add(NoSignedContract);
        }

        var pending = currentMandatoryAckStatuses.Count(status => status == HsAcknowledgementStatus.Pending);
        if (pending > 0)
        {
            unmet.Add(string.Create(CultureInfo.InvariantCulture, $"H&S: {pending} pending"));
        }

        return unmet;
    }

    /// <summary>The audit text of an override: the admin's reason and what it overrode.</summary>
    public static string OverrideAuditReason(string reason, IReadOnlyList<string> unmetItems) =>
        $"Override: {reason} | Unmet: {string.Join("; ", unmetItems)}";
}
