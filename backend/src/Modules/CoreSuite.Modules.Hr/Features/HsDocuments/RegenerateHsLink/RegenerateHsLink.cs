using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.RegenerateHsLink;

/// <summary>A new H&amp;S link, returned once for copying.</summary>
/// <param name="Url">The personal link; it is not stored and cannot be shown again.</param>
/// <param name="ExpiresAt">When the link stops working (UTC).</param>
public sealed record HsLinkResponse(string Url, DateTimeOffset ExpiresAt);

public sealed class RegenerateHsLinkHandler(HrDbContext db, ICurrentUser currentUser, HsLinkService links)
{
    /// <summary>Issues a new link now; the employee's previous link, emailed or copied, stops working.</summary>
    public async Task<Result<HsLinkResponse>> HandleAsync(Guid employeeId, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Share lock: the employee cannot leave the eligible statuses before the new link is committed.
        var locked = await db.LockEmployeesForUseAsync([employeeId], ct);
        if (locked.Count == 0)
        {
            return Result.Failure<HsLinkResponse>(EmployeeErrors.NotFound);
        }

        if (!HsAcknowledgement.IsEligible(locked[0].Status))
        {
            return Result.Failure<HsLinkResponse>(HsDocumentErrors.LinkNotEligible);
        }

        var now = DateTimeOffset.UtcNow;
        var link = await links.IssueAsync(employeeId, now, ct);
        db.AddEmployeeAction(employeeId, EmployeeAuditActions.HsLinkRegenerated, actor, now);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(new HsLinkResponse(link.Url, link.ExpiresAt));
    }
}
