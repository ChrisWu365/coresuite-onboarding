using CoreSuite.Modules.Hr.Features.Sites.CreateSite;
using CoreSuite.Modules.Hr.Features.Sites.GetSite;
using CoreSuite.Modules.Hr.Features.Sites.ListSiteAssignments;
using CoreSuite.Modules.Hr.Features.Sites.ListSites;
using CoreSuite.Modules.Hr.Features.Sites.SetSiteActive;
using CoreSuite.Modules.Hr.Features.Sites.UpdateSite;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Sites;

[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class SitesController : AdminControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SiteResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SiteResponse>>> List(
        [FromServices] ListSitesHandler handler, CancellationToken ct, [FromQuery] bool includeInactive = false) =>
        Ok(await handler.HandleAsync(includeInactive, ct));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<SiteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SiteResponse>> Get(Guid id, [FromServices] GetSiteHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    [HttpGet("{id:guid}/assignments")]
    [ProducesResponseType<IReadOnlyList<SiteAssignmentResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SiteAssignmentResponse>>> ListAssignments(
        Guid id, [FromServices] ListSiteAssignmentsHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(detail: result.Error, statusCode: StatusCodes.Status404NotFound);
    }

    [HttpPost]
    [ProducesResponseType<SiteResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SiteResponse>> Create(
        CreateSiteRequest request, [FromServices] CreateSiteHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(request, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : ToActionResult(result);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<SiteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SiteResponse>> Update(
        Guid id, UpdateSiteRequest request, [FromServices] UpdateSiteHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [HttpPut("{id:guid}/active")]
    [ProducesResponseType<SiteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SiteResponse>> SetActive(
        Guid id, SetSiteActiveRequest request, [FromServices] SetSiteActiveHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    private ActionResult<SiteResponse> ToActionResult(Result<SiteResponse> result)
    {
        if (result.IsSuccess)
        {
            return result.Value;
        }

        if (result.Error == SiteErrors.NotFound)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status404NotFound);
        }

        // A taken name is reported like a validation error on "name", so a form can show it next to the field.
        ModelState.AddModelError("name", result.Error);
        return ValidationProblem(statusCode: StatusCodes.Status409Conflict);
    }
}
