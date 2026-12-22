using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Identity.Features.Platform.ChangeTenantStatus;

/// <summary>Move a company to another status.</summary>
/// <param name="Status">The target status; it must be one of the company's <c>allowedStatuses</c>.</param>
/// <param name="Reason">Why. Required for <c>Suspended</c>; an optional note for the others. At most 500 characters.</param>
/// <param name="Version">The <c>version</c> the page was loaded with.</param>
public sealed record ChangeTenantStatusRequest(
    [property: JsonRequired] TenantStatus Status,
    string? Reason,
    [property: JsonRequired] uint Version);

public sealed class ChangeTenantStatusValidator : AbstractValidator<ChangeTenantStatusRequest>
{
    public ChangeTenantStatusValidator()
    {
        RuleFor(request => request.Reason).NotEmpty().When(request => request.Status == TenantStatus.Suspended).WithMessage("Give a reason for suspending the company.");
        RuleFor(request => request.Reason).MaximumLength(AuditLog.NoteMaxLength).WithMessage($"The reason must be at most {AuditLog.NoteMaxLength} characters.");
    }
}

/// <summary>
/// Lock the company row, compare the version, fire the state machine's trigger for the target (a move it does not allow is 409 and
/// changes nothing), write the history row with the reason, commit. Only the machine moves the status (AC-34.10, AC-34.11, AC-34.14).
/// </summary>
public sealed class ChangeTenantStatusHandler(IdentityDbContext db, ICurrentUser currentUser, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(string id, ChangeTenantStatusRequest request, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var actor = Guid.Parse(currentUser.RequireUserId());
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.LockForChangeAsync(id, request.Version, ct);
        if (locked.IsFailure)
        {
            return Result.Failure<TenantDetail>(locked.Error);
        }

        var tenant = locked.Value;
        try
        {
            tenant.MoveTo(request.Status);
        }
        catch (DomainException exception)
        {
            return Result.Failure<TenantDetail>(exception.Error);
        }

        db.RecordPlatform(actor, tenant.Id, ActionFor(request.Status), now, string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim());
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToDetailAsync(tenant, directory, now, ct));
    }

    private static AuditAction ActionFor(TenantStatus target) => target switch
    {
        TenantStatus.Active => AuditAction.TenantActivated,
        TenantStatus.PastDue => AuditAction.TenantMarkedPastDue,
        _ => AuditAction.TenantSuspended,
    };
}
