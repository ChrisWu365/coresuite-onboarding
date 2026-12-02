using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace CoreSuite.Modules.Identity.Features.Me;

public sealed record MeResponse(string UserId, string Email, IReadOnlyList<string> Roles);

public sealed class MeController(ICurrentUser currentUser) : AdminControllerBase
{
    /// <summary>The signed-in administrator, as described by the access token.</summary>
    [HttpGet]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public ActionResult<MeResponse> Get() => new MeResponse(
        currentUser.UserId ?? string.Empty,
        User.FindFirst(Claims.Email)?.Value ?? string.Empty,
        [.. User.FindAll(Claims.Role).Select(claim => claim.Value)]);
}
