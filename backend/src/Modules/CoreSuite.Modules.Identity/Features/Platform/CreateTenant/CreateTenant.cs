using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CoreSuite.Modules.Identity.Features.Platform.CreateTenant;

/// <summary>Create a company.</summary>
/// <param name="Name">The company name, 1 to 200 characters, not used by another company (ignoring case).</param>
/// <param name="Status">The starting status: <c>Trial</c> or <c>Active</c>.</param>
/// <param name="ExpiresOn">The last day with access, a New Zealand calendar day, today or later; omit for no end.</param>
public sealed record CreateTenantRequest(string Name, [property: JsonRequired] TenantStatus Status, DateOnly? ExpiresOn);

public sealed class CreateTenantValidator : AbstractValidator<CreateTenantRequest>
{
    public CreateTenantValidator()
    {
        RuleFor(request => request.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Enter the company name.")
            .MaximumLength(Tenant.NameMaxLength).WithMessage($"The name must be at most {Tenant.NameMaxLength} characters.");
        RuleFor(request => request.Status)
            .Must(status => status is TenantStatus.Trial or TenantStatus.Active).WithMessage("A company starts as Trial or Active.");
    }
}

/// <summary>
/// One transaction: name check → tenant with its three system roles and a history row → the Hr module seeds the email templates on the
/// same connection and transaction → commit. A failure at any step rolls everything back, so no half-made company is usable (AC-34.7).
/// </summary>
public sealed class CreateTenantHandler(IdentityDbContext db, ICurrentUser currentUser, ITenantSetup setup, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(CreateTenantRequest request, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var actor = Guid.Parse(currentUser.RequireUserId());
        var name = request.Name.Trim();
        DateTimeOffset? endOfAccess = null;
        if (request.ExpiresOn is { } day)
        {
            if (day < NzCalendar.Today(now))
            {
                return Result.Failure<TenantDetail>(PlatformErrors.ExpiryInPast);
            }

            endOfAccess = NzCalendar.StartOfNextDay(day);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.NameInUseAsync(name, null, ct))
        {
            return Result.Failure<TenantDetail>(PlatformErrors.NameInUse);
        }

        var tenant = Tenant.Create(Guid.NewGuid().ToString(), name, request.Status, endOfAccess);
        db.Tenants.Add(tenant);
        db.RecordPlatform(actor, tenant.Id, AuditAction.TenantCreated, now);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (PlatformData.IsNameIndexViolation(exception))
        {
            // Two requests for one name at once: the unique index decides, the loser gets the same answer as the pre-check's.
            return Result.Failure<TenantDetail>(PlatformErrors.NameInUse);
        }

        await setup.SeedAsync(tenant.Id, transaction.GetDbTransaction(), ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToDetailAsync(tenant, directory, now, ct));
    }
}
