using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Members.RemoveMember;

/// <summary>Takes a member's access to this tenant away. Their account, other tenants and the history they wrote stay (AC-33.16).</summary>
public sealed class RemoveMemberHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time)
{
    public Task<Result> HandleAsync(Guid userId, CancellationToken ct) =>
        MemberRemoval.RemoveAsync(db, time, current.TenantId, Guid.Parse(currentUser.RequireUserId()), userId, ct);
}
