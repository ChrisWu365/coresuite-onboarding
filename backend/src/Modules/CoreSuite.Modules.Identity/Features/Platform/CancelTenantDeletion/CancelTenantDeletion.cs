using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Platform.CancelTenantDeletion;

/// <summary>Cancel the waiting deletion of a company.</summary>
/// <param name="Version">The <c>version</c> the page was loaded with.</param>
public sealed record CancelTenantDeletionRequest([property: JsonRequired] uint Version);

/// <summary>Lock the company → version, is it leaving → the status before, the request cancelled, history → commit → email to every member (AC-60.7).</summary>
public sealed class CancelTenantDeletionHandler(
    IdentityDbContext db, ICurrentUser currentUser, AccountEmailChannel emails, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(string id, CancelTenantDeletionRequest request, CancellationToken ct)
    {
        var actor = Guid.Parse(currentUser.RequireUserId());
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.LockForChangeAsync(id, request.Version, ct);
        if (locked.IsFailure)
        {
            return Result.Failure<TenantDetail>(locked.Error);
        }

        var tenant = locked.Value;
        if (tenant.Status != TenantStatus.Leaving)
        {
            return Result.Failure<TenantDetail>(PlatformErrors.NotLeaving);
        }

        var deletion = await db.TenantDeletions.SingleAsync(row => row.TenantId == tenant.Id && row.Status == TenantDeletionStatus.Scheduled, ct);
        tenant.CancelDeletion();
        deletion.Cancel(actor, now);
        db.RecordPlatform(actor, tenant.Id, AuditAction.TenantDeletionCancelled, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        await emails.EnqueueForMembersAsync(
            db, tenant.Id, to => AccountEmailTexts.CompanyDeletionCancelled(to, tenant.Name, tenant.Id), CancellationToken.None);
        return Result.Success(await db.ToDetailAsync(tenant, directory, now, CancellationToken.None));
    }
}
