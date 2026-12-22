using System.Globalization;
using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Platform.ChangeTenantExpiry;

/// <summary>Set, change or clear the last day with access.</summary>
/// <param name="ExpiresOn">The last day with access, a New Zealand calendar day, today or later; omit to clear it.</param>
/// <param name="Version">The <c>version</c> the page was loaded with.</param>
public sealed record ChangeTenantExpiryRequest(DateOnly? ExpiresOn, [property: JsonRequired] uint Version);

/// <summary>
/// Lock the company row, compare the version, store the start of the next New Zealand day as <c>ExpiresAt</c> (so the whole last day has
/// access), write the history row with the old and new day, commit. Applies at once: the guard reads the row on every request (AC-34.12).
/// </summary>
public sealed class ChangeTenantExpiryHandler(IdentityDbContext db, ICurrentUser currentUser, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(string id, ChangeTenantExpiryRequest request, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var actor = Guid.Parse(currentUser.RequireUserId());
        if (request.ExpiresOn is { } day && day < NzCalendar.Today(now))
        {
            return Result.Failure<TenantDetail>(PlatformErrors.ExpiryInPast);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.LockForChangeAsync(id, request.Version, ct);
        if (locked.IsFailure)
        {
            return Result.Failure<TenantDetail>(locked.Error);
        }

        var tenant = locked.Value;
        var before = Show(tenant.ExpiresOn());
        tenant.SetExpiry(request.ExpiresOn is { } last ? NzCalendar.StartOfNextDay(last) : null);
        db.RecordPlatform(actor, tenant.Id, AuditAction.TenantExpiryChanged, now, $"{before} -> {Show(request.ExpiresOn)}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToDetailAsync(tenant, directory, now, ct));
    }

    private static string Show(DateOnly? day) => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "none";
}
