using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsDocuments;

/// <summary>An acknowledgement row with its document and whether a newer version has replaced it.</summary>
internal sealed class HsAcknowledgementRow
{
    public required HsAcknowledgement Ack { get; init; }

    public required HsDocument Document { get; init; }

    /// <summary>True when the row is <c>Pending</c> and the document has a newer version (AC-05.20); computed, never stored.</summary>
    public required bool IsSuperseded { get; init; }
}

internal static class HsAcknowledgementRows
{
    /// <summary>
    /// Every acknowledgement row of an employee in display order: title, document id (titles are not unique, so two
    /// same-titled documents never interleave their versions), newest version first. The one definition of "superseded"
    /// for the admin's employee view and the employee's link page.
    /// </summary>
    public static IQueryable<HsAcknowledgementRow> RowsOfEmployee(this HrDbContext db, Guid employeeId) =>
        db.HsAcknowledgements.AsNoTracking()
            .Where(ack => ack.EmployeeId == employeeId)
            .Join(db.HsDocuments, ack => ack.HsDocumentId, document => document.Id, (ack, document) => new HsAcknowledgementRow
            {
                Ack = ack,
                Document = document,
                IsSuperseded = ack.Status == HsAcknowledgementStatus.Pending && ack.DocumentVersion < document.CurrentVersion,
            })
            .OrderBy(row => row.Document.Title).ThenBy(row => row.Document.Id)
            .ThenByDescending(row => row.Ack.DocumentVersion).ThenBy(row => row.Ack.Id);
}
