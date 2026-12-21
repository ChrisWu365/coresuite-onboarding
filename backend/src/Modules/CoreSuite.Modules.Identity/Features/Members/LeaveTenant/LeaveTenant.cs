using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Features.Members.LeaveTenant;

/// <summary>The caller leaves the current tenant (AC-33.19), within the last-owner rule (AC-33.17).</summary>
public sealed class LeaveTenantHandler(IdentityDbContext db, CurrentMember current, ICurrentUser currentUser, TimeProvider time)
{
    public Task<Result> HandleAsync(CancellationToken ct)
    {
        var self = Guid.Parse(currentUser.RequireUserId());
        return MemberRemoval.RemoveAsync(db, time, current.TenantId, self, self, ct);
    }
}
