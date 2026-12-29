using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>Tells every member once that the day is near (AC-60.9).</summary>
public sealed class DeletionReminder(IdentityDbContext db, AccountEmailChannel emails, TimeProvider time)
{
    public async Task SendAsync(Guid deletionId, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        // One conditional statement: marked first, so it goes once, also with two rounds or a cancellation at this moment.
        var marked = await db.TenantDeletions
            .Where(row => row.Id == deletionId && row.Status == TenantDeletionStatus.Scheduled && row.HeldAt == null && row.RemindedAt == null)
            .ExecuteUpdateAsync(row => row.SetProperty(deletion => deletion.RemindedAt, now), ct);
        if (marked == 0)
        {
            return;
        }

        var deletion = await db.TenantDeletions.AsNoTracking().SingleAsync(row => row.Id == deletionId, ct);
        var name = await db.Tenants.Where(tenant => tenant.Id == deletion.TenantId).Select(tenant => tenant.Name).SingleAsync(ct);
        // DueAt is a moment within a day, not the end of one: the data goes on the day it lies in.
        var day = NzCalendar.Today(deletion.DueAt);
        await emails.EnqueueForMembersAsync(
            db, deletion.TenantId, to => AccountEmailTexts.CompanyDeletionReminder(to, name, deletion.TenantId, day), ct);
    }
}
