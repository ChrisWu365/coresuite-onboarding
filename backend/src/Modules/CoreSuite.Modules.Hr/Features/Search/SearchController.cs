using CoreSuite.Modules.Hr.Features.Search.GlobalSearch;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Search;

[Route("api/admin/search")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class SearchController : AdminControllerBase
{
    // Open to every member: the handler asks for each area's own permission (AC-59.1).
    [AnyMember]
    [OpenToSiteLimited]
    [HttpGet]
    [ProducesResponseType<SearchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SearchResponse>> Search(
        [FromServices] GlobalSearchHandler handler, CancellationToken ct, [FromQuery] string? search = null) =>
        ToActionResult(await handler.HandleAsync(search, ct));
}
