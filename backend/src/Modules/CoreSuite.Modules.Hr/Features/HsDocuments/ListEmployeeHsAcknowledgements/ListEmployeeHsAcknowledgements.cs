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
        var rows = await db.RowsOfEmployee(employeeId)
            .Select(row => new EmployeeHsAcknowledgementResponse(
                row.Ack.Id,
                row.Document.Id,
                row.Document.Title,
                row.Ack.DocumentVersion,
                row.Ack.Status,
                row.IsSuperseded,
                row.Ack.AssignedAt,
                row.Ack.AcknowledgedAt))
            .ToListAsync(ct);
        return Result.Success<IReadOnlyList<EmployeeHsAcknowledgementResponse>>(rows);
    }
}
