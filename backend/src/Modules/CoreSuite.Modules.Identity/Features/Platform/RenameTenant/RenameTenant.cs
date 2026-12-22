using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Platform.RenameTenant;

/// <summary>Rename a company.</summary>
/// <param name="Name">The new name, 1 to 200 characters, not used by another company (ignoring case).</param>
/// <param name="Version">The <c>version</c> the page was loaded with.</param>
public sealed record RenameTenantRequest(string Name, [property: JsonRequired] uint Version);

public sealed class RenameTenantValidator : AbstractValidator<RenameTenantRequest>
{
    public RenameTenantValidator()
    {
        RuleFor(request => request.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Enter the company name.")
            .MaximumLength(Tenant.NameMaxLength).WithMessage($"The name must be at most {Tenant.NameMaxLength} characters.");
    }
}

/// <summary>Lock the company row, compare the version, check the name, rename, write the history row, commit (AC-34.13, AC-34.14, AC-34.27).</summary>
public sealed class RenameTenantHandler(IdentityDbContext db, ICurrentUser currentUser, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(string id, RenameTenantRequest request, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var actor = Guid.Parse(currentUser.RequireUserId());
        var name = request.Name.Trim();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.LockForChangeAsync(id, request.Version, ct);
        if (locked.IsFailure)
        {
            return Result.Failure<TenantDetail>(locked.Error);
        }

        var tenant = locked.Value;
        if (await db.NameInUseAsync(name, tenant.Id, ct))
        {
            return Result.Failure<TenantDetail>(PlatformErrors.NameInUse);
        }

        var before = tenant.Name;
        tenant.Rename(name);
        db.RecordPlatform(actor, tenant.Id, AuditAction.TenantRenamed, now, $"{before} -> {name}");
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (PlatformData.IsNameIndexViolation(exception))
        {
            return Result.Failure<TenantDetail>(PlatformErrors.NameInUse);
        }

        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToDetailAsync(tenant, directory, now, ct));
    }
}
