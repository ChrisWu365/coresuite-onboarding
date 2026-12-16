using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Base for every <c>/api/admin/*</c> controller: fixes the route prefix and requires the Admin policy,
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
    public const string PolicyName = "Admin";

    public const string RoleName = "Admin";
}
