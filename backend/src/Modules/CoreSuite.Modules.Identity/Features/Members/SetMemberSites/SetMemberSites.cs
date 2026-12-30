using System.Text.Json.Serialization;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Identity.Features.Members.SetMemberSites;

/// <summary>Limit a member to some sites, or remove the limit.</summary>
/// <param name="SiteLimited">True to limit the member to <c>siteIds</c>; false to remove the limit.</param>
/// <param name="SiteIds">The sites of the limit, at most 100; empty without a limit. A limit without any site means they see nobody.</param>
public sealed record SetMemberSitesRequest([property: JsonRequired] bool SiteLimited, [property: JsonRequired] IReadOnlyList<Guid> SiteIds);

public sealed class SetMemberSitesValidator : AbstractValidator<SetMemberSitesRequest>
{
    public SetMemberSitesValidator() => RuleFor(request => request.SiteIds)
        .Cascade(CascadeMode.Stop)
        .NotNull().WithMessage("Sites are required.")
        .Custom((ids, context) => SiteLimitChoice.Check(context, context.InstanceToValidate.SiteLimited, ids));
}

/// <summary>
/// Read the sites → lock the tenant row → read the caller and the member now → refuse → change → history → commit. The sites are
/// read first, through the module that owns them, on its own connection. The tenant lock is the one a change of role takes, so
/// nobody becomes Owner while being limited.
/// </summary>
public sealed class SetMemberSitesHandler(
    IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time, ISiteDirectory directory)
{
    public async Task<Result<MemberResponse>> HandleAsync(Guid userId, SetMemberSitesRequest request, CancellationToken ct)
    {
        var tenantId = current.TenantId;
        var actor = Guid.Parse(currentUser.RequireUserId());
        var sites = await directory.ListAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockTenantAsync(tenantId, ct);

        var caller = await db.RoleOfAsync(tenantId, actor, ct);
        if (caller is null || !caller.Permissions.Contains(PermissionKey.MembersManage))
        {
            return Result.Failure<MemberResponse>(MembersErrors.RoleNotAllowed);
        }

        var member = await db.TenantMembers.SingleOrDefaultAsync(row => row.TenantId == tenantId && row.UserId == userId, ct);
        var held = member is null ? null : await db.RoleInTenantAsync(tenantId, member.RoleId, ct);
        if (member is null || held is null)
        {
            return Result.Failure<MemberResponse>(MembersErrors.MemberNotFound);
        }

        var chosen = request.SiteIds.Distinct().ToArray();
        var names = SiteLimitChoice.NamesOf(sites, chosen);
        if (Refusal(caller, held, userId == actor, names is not null) is { } refusal)
        {
            return Result.Failure<MemberResponse>(refusal);
        }

        if (member.SiteLimited != request.SiteLimited || !member.SiteIds.ToHashSet().SetEquals(chosen))
        {
            var before = sites.Where(site => member.SiteIds.Contains(site.Id)).Select(site => site.Name).ToList();
            var note = SiteHistory.Change(member.SiteLimited, before, request.SiteLimited, names!);
            member.SiteLimited = request.SiteLimited;
            member.SiteIds = chosen;
            db.Record(actor, tenantId, AuditAction.MemberSitesChanged, userId, time.GetUtcNow(), note);
            await db.SaveChangesAsync(ct);
        }

        var email = await db.Users.AsNoTracking().Where(user => user.Id == userId).Select(user => user.Email).SingleAsync(ct) ?? string.Empty;
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(MembersData.ToResponse(member, email, held, actor, caller));
    }

    private static Error? Refusal(HeldRole caller, TenantRole held, bool oneself, bool sitesKnown)
    {
        if (!MemberRules.CanTouch(caller, held))
        {
            return MembersErrors.RoleNotAllowed;
        }

        if (held.SystemKey == SystemRole.Owner)
        {
            return MembersErrors.OwnerNotLimitable;
        }

        if (oneself)
        {
            return MembersErrors.OwnLimit;
        }

        return sitesKnown ? null : MembersErrors.UnknownSite;
    }
}
