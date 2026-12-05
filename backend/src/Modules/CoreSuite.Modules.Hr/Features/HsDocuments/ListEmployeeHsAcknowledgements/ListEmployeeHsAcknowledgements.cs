using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.ListEmployeeHsAcknowledgements;

/// <summary>One H&amp;S document version an employee has to acknowledge, or has acknowledged.</summary>
/// <param name="Id">The acknowledgement id.</param>
/// <param name="HsDocumentId">The H&amp;S document id.</param>
/// <param name="Title">The document title.</param>
/// <param name="Version">The document version this row is for.</param>
/// <param name="Status"><c>Pending</c> or <c>Acknowledged</c>.</param>
/// <param name="IsSuperseded">True when the row is <c>Pending</c> and a newer version of the document has been published.</param>
/// <param name="AssignedAt">When the row was created (UTC).</param>
/// <param name="AcknowledgedAt">When the employee acknowledged it (UTC); empty while pending.</param>
public sealed record EmployeeHsAcknowledgementResponse(
    Guid Id,
    Guid HsDocumentId,
    string Title,
    int Version,
    HsAcknowledgementStatus Status,
    bool IsSuperseded,
    DateTimeOffset AssignedAt,
    DateTimeOffset? AcknowledgedAt);

public sealed class ListEmployeeHsAcknowledgementsHandler(HrDbContext db)
{
    /// <summary>Every acknowledgement row of an employee (all versions, inactive documents included); empty when there are none.</summary>
    public async Task<Result<IReadOnlyList<EmployeeHsAcknowledgementResponse>>> HandleAsync(Guid employeeId, CancellationToken ct)
    {
        if (!await db.Employees.AnyAsync(employee => employee.Id == employeeId, ct))
        {
            return Result.Failure<IReadOnlyList<EmployeeHsAcknowledgementResponse>>(EmployeeErrors.NotFound);
        }

        // Superseded is computed from the document's current version, so publishing never rewrites the old rows.
        var rows = await db.HsAcknowledgements.AsNoTracking()
            .Where(ack => ack.EmployeeId == employeeId)
            .Join(db.HsDocuments, ack => ack.HsDocumentId, document => document.Id, (ack, document) => new { ack, document })
            // Titles are not unique: the document id keeps two same-titled documents from interleaving their versions.
            .OrderBy(pair => pair.document.Title).ThenBy(pair => pair.document.Id).ThenByDescending(pair => pair.ack.DocumentVersion).ThenBy(pair => pair.ack.Id)
            .Select(pair => new EmployeeHsAcknowledgementResponse(
                pair.ack.Id,
                pair.document.Id,
                pair.document.Title,
                pair.ack.DocumentVersion,
                pair.ack.Status,
                pair.ack.Status == HsAcknowledgementStatus.Pending && pair.ack.DocumentVersion < pair.document.CurrentVersion,
                pair.ack.AssignedAt,
                pair.ack.AcknowledgedAt))
            .ToListAsync(ct);
        return Result.Success<IReadOnlyList<EmployeeHsAcknowledgementResponse>>(rows);
    }
}
