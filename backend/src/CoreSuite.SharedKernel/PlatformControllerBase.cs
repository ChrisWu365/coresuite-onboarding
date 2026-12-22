using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Base for every <c>/api/platform/*</c> controller, the operator's area (slice 34): a signed-in user whose account holds the
/// platform right, checked in the tenant middleware on every request (403 <c>platform_forbidden</c>). It names no tenant and
/// gives no access to a tenant's data.
/// </summary>
[ApiController]
[ValidateRequest]
[NoStore]
[TenantAccess(TenantAccessMode.Platform)]
[Authorize(Policy = AdminControllerBase.PolicyName)]
[Route("api/platform/[controller]")]
public abstract class PlatformControllerBase : ResultControllerBase
{
    /// <summary>The reason code of the 403 for a signed-in user without the platform right.</summary>
    public const string ForbiddenReason = "platform_forbidden";
}
