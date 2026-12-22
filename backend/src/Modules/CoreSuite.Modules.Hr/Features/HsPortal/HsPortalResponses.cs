using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.HsDocuments;

namespace CoreSuite.Modules.Hr.Features.HsPortal;

/// <summary>One H&amp;S document version the employee has to acknowledge, or has acknowledged.</summary>
/// <param name="Id">The acknowledgement id, used for the content and acknowledge endpoints.</param>
/// <param name="Title">The document title.</param>
/// <param name="Description">What the document is about, if the admin wrote one.</param>
/// <param name="Version">The document version this row is for.</param>
/// <param name="Status"><c>Pending</c> or <c>Acknowledged</c>.</param>
/// <param name="AssignedAt">When the row was created (UTC).</param>
/// <param name="AcknowledgedAt">When the employee acknowledged it (UTC); empty while pending.</param>
public sealed record HsPortalItemResponse(
    Guid Id,
    string Title,
    string? Description,
    int Version,
    HsAcknowledgementStatus Status,
    DateTimeOffset AssignedAt,
    DateTimeOffset? AcknowledgedAt)
{
    internal static HsPortalItemResponse From(HsAcknowledgementRow row) => new(
        row.Ack.Id, row.Document.Title, row.Document.Description, row.Ack.DocumentVersion, row.Ack.Status, row.Ack.AssignedAt, row.Ack.AcknowledgedAt);
}

/// <summary>What the employee sees when opening the link.</summary>
/// <param name="FirstName">The employee's first name.</param>
/// <param name="ExpiresAt">When the link stops working (UTC).</param>
/// <param name="Items">Pending items not replaced by a newer version, and every acknowledged item; same order as the admin's employee view.</param>
/// <param name="CompanyName">The company that sent the link, shown at the top of the page; empty when it is not known.</param>
public sealed record HsPortalResponse(string FirstName, DateTimeOffset ExpiresAt, IReadOnlyList<HsPortalItemResponse> Items, string? CompanyName = null);

/// <summary>The item after an acknowledgement.</summary>
/// <param name="Item">The acknowledged item.</param>
public sealed record HsPortalAcknowledgedResponse(HsPortalItemResponse Item);

internal static class HsPortalQueries
{
    /// <summary>
    /// The rows a link shows: every <c>Acknowledged</c> row and every <c>Pending</c> row that is not superseded. A
    /// superseded row is only ever <c>Pending</c>, so "not superseded" is exactly that set.
    /// </summary>
    public static IQueryable<HsAcknowledgementRow> VisibleRows(this HrDbContext db, Guid employeeId) =>
        db.RowsOfEmployee(employeeId).Where(row => !row.IsSuperseded);
}
