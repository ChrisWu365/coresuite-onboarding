using CoreSuite.Modules.Identity.Features.Platform.ListDeletedTenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Identity.Features.Platform;

/// <summary>The proof of the companies that were deleted, for the platform administrator. Nothing here can be changed or removed.</summary>
[Route("api/platform/tenant-deletions")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class TenantDeletionsController : PlatformControllerBase
{
    /// <summary>The deleted companies, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DeletedTenant>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DeletedTenant>>> List([FromServices] ListDeletedTenantsHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));
}
