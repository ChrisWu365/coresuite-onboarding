using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Base for every <c>/api/public/*</c> controller: endpoints a person without an account calls, authorized by
/// a secret in the URL instead of a bearer token. Each derived controller declares its own route under
/// <see cref="RoutePrefix"/> and must scope every query by that secret. Requests that have a registered
/// FluentValidation validator are validated before the action runs.
/// </summary>
[ApiController]
[ValidateRequest]
[NoStore]
[TenantAccess(TenantAccessMode.PortalLink)]
[AllowAnonymous]
[EnableRateLimiting(PublicRateLimiting.LookupPolicy)]
public abstract class PublicControllerBase : ResultControllerBase
{
    public const string RoutePrefix = "api/public";
}
