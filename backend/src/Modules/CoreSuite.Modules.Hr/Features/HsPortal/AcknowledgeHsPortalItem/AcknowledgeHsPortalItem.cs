using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsPortal.AcknowledgeHsPortalItem;

public sealed class AcknowledgeHsPortalItemHandler(HrDbContext db)
{
    /// <summary>Acknowledges one of the link employee's rows; acknowledging an acknowledged row changes nothing (AC-05.13).</summary>
    public async Task<Result<HsPortalAcknowledgedResponse>> HandleAsync(string token, Guid acknowledgementId, CancellationToken ct)
    {
        var subject = await db.FindSubjectByTokenAsync(token, ct);
        if (HsPortalAccess.Denial(subject, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<HsPortalAcknowledgedResponse>(denial);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Share lock first: an offboarding cannot slip in between the eligibility check and the acknowledgement.
        // The status checked is the locked one, not the one read above.
        var employee = (await db.LockEmployeesForUseAsync([subject!.EmployeeId], ct)).SingleOrDefault();
        if (employee is null)
        {
            return Result.Failure<HsPortalAcknowledgedResponse>(PortalErrors.NotFound);
        }

        if (!HsAcknowledgement.IsEligible(employee.Status))
        {
            return Result.Failure<HsPortalAcknowledgedResponse>(PortalErrors.Locked);
        }

        var ack = await db.LockHsAcknowledgementAsync(acknowledgementId, subject.EmployeeId, ct);
        if (ack is null)
        {
            return Result.Failure<HsPortalAcknowledgedResponse>(HsPortalErrors.ItemNotFound);
        }

        if (ack.Status == HsAcknowledgementStatus.Pending)
        {
            // No document lock: a concurrent publish serialises as acknowledge-then-publish, and its retarget still
            // creates the new version's row. The row then reads as superseded only after the publish commits.
            if (await db.RowsOfEmployee(subject.EmployeeId).AnyAsync(row => row.Ack.Id == acknowledgementId && row.IsSuperseded, ct))
            {
                return Result.Failure<HsPortalAcknowledgedResponse>(HsPortalErrors.Superseded);
            }

            var now = DateTimeOffset.UtcNow;
            ack.Acknowledge(now);
            db.AddEmployeeAction(subject.EmployeeId, EmployeeAuditActions.HsAcknowledged, AuditLog.EmployeeLinkActor, now, $"{ack.HsDocumentId} v{ack.DocumentVersion}");
            await db.SaveChangesAsync(ct);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        var item = await db.RowsOfEmployee(subject.EmployeeId).Where(row => row.Ack.Id == acknowledgementId).SingleAsync(ct);
        return Result.Success(new HsPortalAcknowledgedResponse(HsPortalItemResponse.From(item)));
    }
}
