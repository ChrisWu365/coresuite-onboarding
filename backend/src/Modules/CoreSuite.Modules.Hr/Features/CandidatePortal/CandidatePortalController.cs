using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;
using CoreSuite.Modules.Hr.Features.CandidatePortal.UploadCandidateDocument;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

/// <summary>
/// What a candidate can do with the secret link: read their own form, upload documents and submit. There is
/// deliberately no download route here; file content is served to administrators only.
/// </summary>
[Route(RoutePrefix + "/candidates/{token}")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class CandidatePortalController : PublicControllerBase
{
    /// <summary>Value of the <c>reason</c> member of a 403 when the link is past its expiry.</summary>
    public const string ExpiredReason = "expired";

    /// <summary>Value of the <c>reason</c> member of a 403 when the candidate's status no longer allows changes.</summary>
    public const string LockedReason = "locked";

    [HttpGet]
    [ProducesResponseType<CandidateFormResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CandidateFormResponse>> Get(
        string token, [FromServices] GetCandidateFormHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, ct));

    [HttpPost("documents")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<DocumentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentResponse>> UploadDocument(
        string token, [FromForm] UploadCandidateDocumentRequest request, [FromServices] UploadCandidateDocumentHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(token, request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToActionResult(result);
    }

    [HttpPost("submit")]
    [ProducesResponseType<CandidateSubmittedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateSubmittedResponse>> Submit(
        string token, SubmitCandidateRequest request, [FromServices] SubmitCandidateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, request, ct));

    private ActionResult<T> ToActionResult<T>(Result<T> result)
    {
        switch (result.Error)
        {
            case null:
                return result.Value;
            case PortalErrors.NotFound:
                return Problem(detail: result.Error, statusCode: StatusCodes.Status404NotFound);
            case PortalErrors.Expired:
                return Forbidden(result.Error, ExpiredReason);
            case PortalErrors.Locked:
                return Forbidden(result.Error, LockedReason);
            default:
                // A rule of the candidate's lifecycle refused the change, reported under "status" like the admin API.
                ModelState.AddModelError("status", result.Error);
                return ValidationProblem(statusCode: StatusCodes.Status409Conflict);
        }
    }

    // The reason is machine-readable so the portal can show the right message without parsing the text.
    private ObjectResult Forbidden(string detail, string reason) => Problem(
        detail: detail,
        statusCode: StatusCodes.Status403Forbidden,
        extensions: new Dictionary<string, object?> { ["reason"] = reason });
}
