using System.Globalization;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>The emails of the deletion itself (AC-60.9, AC-60.20). No link and no data of the company.</summary>
public static partial class AccountEmailTexts
{
    public static AccountEmail CompanyDeletionReminder(string to, string companyName, string companyId, DateOnly day) => new(
        AccountEmailKinds.CompanyDeletionReminder,
        to,
        $"Reminder: {companyName} and its data will be deleted soon",
        $"""
        On {day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)} (New Zealand time) {companyName} on CoreSuite and its data will be deleted for good.

        Until then an Owner can still export all data and files: sign in to CoreSuite and open the data export. The company has to keep its records itself.

        If this is wrong, contact the provider of your CoreSuite service before that day and give them this company id: {companyId}
        """);

    public static AccountEmail CompanyDeleted(string to, string companyName, string companyId) => new(
        AccountEmailKinds.CompanyDeleted,
        to,
        $"{companyName} was deleted from CoreSuite",
        $"""
        The waiting period has ended. The records of {companyName} on CoreSuite were deleted, and its stored files are being removed now.

        If you have questions, contact the provider of your CoreSuite service and give them this company id: {companyId}
        """);

    /// <summary>The proof for the administrator who asked: the same content as the page and the list.</summary>
    public static AccountEmail CompanyDeletionProof(string to, DeletionProof proof) => new(
        AccountEmailKinds.CompanyDeletionProof,
        to,
        "Proof of a deleted company",
        $"""
        A company was deleted from CoreSuite. Keep this record.

        Deletion id: {proof.Id}
        Company id: {proof.TenantId}
        Reason: {proof.Reason}
        Asked for: {NzCalendar.DateAndTime(proof.RequestedAt)} (New Zealand time), by account {proof.RequestedBy}
        Deleted: {NzCalendar.DateAndTime(proof.DeletedAt)} (New Zealand time)
        Files: {proof.FileCount}

        Deleted rows:
        {string.Join('\n', proof.RowCounts.OrderBy(count => count.Key, StringComparer.Ordinal).Select(count => $"{count.Key}: {count.Value}"))}

        Not reached by the deletion: backups (encrypted, up to about 6 months), emails already sent, logs with ids, and files of an upload that broke off.
        """);
}
