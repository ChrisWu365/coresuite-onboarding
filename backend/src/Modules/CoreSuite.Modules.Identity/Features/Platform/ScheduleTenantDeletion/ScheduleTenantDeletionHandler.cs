using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Identity.Features.Platform.ScheduleTenantDeletion;

/// <summary>
/// Name (a wrong one uses up no code) → code → lock the company → version, first company, state machine → the request and the history
/// → commit → email to every member (AC-60.1 to AC-60.3, AC-60.9).
/// </summary>
public sealed class ScheduleTenantDeletionHandler(
    IdentityDbContext db, UserManager<IdentityUser<Guid>> users, AuthenticatorCodeCheck codes, ICurrentUser currentUser,
    AccountEmailChannel emails, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(string id, ScheduleTenantDeletionRequest request, CancellationToken ct)
    {
        var actor = Guid.Parse(currentUser.RequireUserId());
        if (await CheckNameAndCodeAsync(actor, id, request, ct) is { } wrong)
        {
            return Result.Failure<TenantDetail>(wrong);
        }

        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.LockForChangeAsync(id, request.Version, ct);
        if (locked.IsFailure)
        {
            return Result.Failure<TenantDetail>(locked.Error);
        }

        var tenant = locked.Value;
        if (Refusal(tenant, request) is { } refused)
        {
            return Result.Failure<TenantDetail>(refused);
        }

        tenant.ScheduleDeletion();
        var deletion = TenantDeletion.Schedule(tenant.Id, request.Reason, actor);
        db.TenantDeletions.Add(deletion);
        db.RecordPlatform(actor, tenant.Id, AuditAction.TenantDeletionScheduled, now);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (IsSecondRequest(exception))
        {
            return Result.Failure<TenantDetail>(PlatformErrors.TenantLeaving);
        }

        await transaction.CommitAsync(CancellationToken.None);
        // DueAt is a moment within a day, not the end of one: the data goes on the day it lies in.
        var day = NzCalendar.Today(deletion.DueAt);
        await emails.EnqueueForMembersAsync(
            db, tenant.Id, to => AccountEmailTexts.CompanyDeletionScheduled(to, tenant.Name, tenant.Id, day), CancellationToken.None);
        return Result.Success(await db.ToDetailAsync(tenant, directory, now, CancellationToken.None));
    }

    // The partial unique index: at most one waiting request per company.
    private static bool IsSecondRequest(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: TenantDeletionConfiguration.ScheduledIndex };

    private async Task<Error?> CheckNameAndCodeAsync(Guid actor, string id, ScheduleTenantDeletionRequest request, CancellationToken ct)
    {
        var name = await db.Tenants.Where(tenant => tenant.Id == id).Select(tenant => tenant.Name).SingleOrDefaultAsync(ct);
        if (name is null)
        {
            return PlatformErrors.TenantNotFound;
        }

        if (!string.Equals(name, request.CompanyName, StringComparison.Ordinal))
        {
            return PlatformErrors.CompanyNameMismatch;
        }

        var account = await users.FindByIdAsync(actor.ToString()) ?? throw new InvalidOperationException("The signed-in account does not exist.");
        var code = string.Concat(request.Code.Where(character => !char.IsWhiteSpace(character)));
        return await codes.CheckAsync(account, code) switch
        {
            ExportCodeResult.Confirmed => null,
            ExportCodeResult.Locked => PlatformErrors.AccountLocked,
            _ => PlatformErrors.WrongCode,
        };
    }

    // Under the lock: the name may have changed since it was compared.
    private static Error? Refusal(Tenant tenant, ScheduleTenantDeletionRequest request)
    {
        if (tenant.Id == DefaultTenant.Id)
        {
            return PlatformErrors.FirstCompany;
        }

        return tenant.LeavingRefusal()
            ?? (string.Equals(tenant.Name, request.CompanyName, StringComparison.Ordinal) ? null : PlatformErrors.CompanyNameMismatch);
    }
}
