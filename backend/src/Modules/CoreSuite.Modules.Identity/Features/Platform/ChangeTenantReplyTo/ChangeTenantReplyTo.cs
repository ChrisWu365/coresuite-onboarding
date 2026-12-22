using System.Net.Mail;
using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Identity.Features.Platform.ChangeTenantReplyTo;

/// <summary>Set, change or clear the address replies to the company's emails go to.</summary>
/// <param name="ReplyTo">One email address of at most 256 characters, any domain; omit or send null to clear it.</param>
/// <param name="Version">The <c>version</c> the page was loaded with.</param>
public sealed record ChangeTenantReplyToRequest(string? ReplyTo, [property: JsonRequired] uint Version);

public sealed class ChangeTenantReplyToValidator : AbstractValidator<ChangeTenantReplyToRequest>
{
    public ChangeTenantReplyToValidator()
    {
        RuleFor(request => request.ReplyTo)
            .Cascade(CascadeMode.Stop)
            .Must(address => address!.Trim().Length <= Tenant.ReplyToMaxLength).WithMessage($"The address must be at most {Tenant.ReplyToMaxLength} characters.")
            .Must(IsOneAddress).WithMessage("Enter one valid email address.")
            .When(request => !string.IsNullOrWhiteSpace(request.ReplyTo));
    }

    // One bare address, as the sending address is checked at start-up: a list, a display name or a comment would put more than one
    // mailbox (or text) into the Reply-To header.
    private static bool IsOneAddress(string? address) =>
        MailAddress.TryCreate(address!.Trim(), out var parsed) && parsed.Address == address.Trim() && parsed.Host.Contains('.', StringComparison.Ordinal);
}

/// <summary>Lock the company row, compare the version, set or clear the address, write the history row with the new address, commit (AC-34.20, AC-42.1).</summary>
public sealed class ChangeTenantReplyToHandler(IdentityDbContext db, ICurrentUser currentUser, ITenantDirectory directory, TimeProvider time)
{
    public async Task<Result<TenantDetail>> HandleAsync(string id, ChangeTenantReplyToRequest request, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var actor = Guid.Parse(currentUser.RequireUserId());
        var address = string.IsNullOrWhiteSpace(request.ReplyTo) ? null : request.ReplyTo.Trim();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var locked = await db.LockForChangeAsync(id, request.Version, ct);
        if (locked.IsFailure)
        {
            return Result.Failure<TenantDetail>(locked.Error);
        }

        var tenant = locked.Value;
        tenant.SetReplyTo(address);
        db.RecordPlatform(actor, tenant.Id, AuditAction.TenantReplyToChanged, now, address ?? string.Empty);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToDetailAsync(tenant, directory, now, ct));
    }
}
