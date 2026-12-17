using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Base for every <c>/api/admin/*</c> controller: fixes the route prefix and requires a signed-in user (bearer token); what the user may do is decided per endpoint by <see cref="RequirePermissionAttribute"/> in the tenant middleware,
/// so a new admin endpoint cannot be exposed without authorization by accident. Requests that have a
/// registered FluentValidation validator are validated before the action runs.
/// </summary>
[ApiController]
[ValidateRequest]
[NoStore]
[TenantAccess(TenantAccessMode.Member)]
[Authorize(Policy = PolicyName)]
[Route("api/admin/[controller]")]
public abstract class AdminControllerBase : ResultControllerBase
{
    /// <summary>The authorization policy of every admin endpoint: a signed-in user with a bearer token.</summary>
    public const string PolicyName = "SignedIn";
}
