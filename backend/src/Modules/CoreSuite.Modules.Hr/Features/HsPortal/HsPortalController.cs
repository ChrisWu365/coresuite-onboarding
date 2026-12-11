using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.Features.HsPortal.AcknowledgeHsPortalItem;
using CoreSuite.Modules.Hr.Features.HsPortal.DownloadHsPortalContent;
using CoreSuite.Modules.Hr.Features.HsPortal.GetHsPortal;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.HsPortal;

/// <summary>
/// What an employee can do with their emailed H&amp;S link: see their own documents, read each exact version and
/// acknowledge it. The link is the only credential; every query is scoped by the employee it resolves to.
/// </summary>
[LogPortalRejections]
[Route(RoutePrefix + "/hs/{token}")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
public sealed class HsPortalController : PublicControllerBase
{
    [HttpGet]
    [ProducesResponseType<HsPortalResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<HsPortalResponse>> Get(
        string token, [FromServices] GetHsPortalHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, ct));

    [HttpGet("acknowledgements/{acknowledgementId:guid}/content")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, PdfUploadRules.ContentType)]
    public async Task<ActionResult> Download(
        string token, Guid acknowledgementId, [FromServices] DownloadHsPortalContentHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(token, acknowledgementId, ct);
        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : ToProblem(result.Error);
    }

    [HttpPost("acknowledgements/{acknowledgementId:guid}")]
    [ProducesResponseType<HsPortalAcknowledgedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HsPortalAcknowledgedResponse>> Acknowledge(
        string token, Guid acknowledgementId, [FromServices] AcknowledgeHsPortalItemHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, acknowledgementId, ct));
}
