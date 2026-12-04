using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;
using CoreSuite.Modules.Hr.Features.CandidatePortal.UploadCandidateDocument;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

/// <summary>
/// What a candidate can do with the secret link: read their own form, upload documents and submit. There is
/// deliberately no download route here; file content is served to administrators only.
/// </summary>
[Route(RoutePrefix + "/candidates/{token}")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
public sealed class CandidatePortalController : PublicControllerBase
{
    [HttpGet]
    [ProducesResponseType<CandidateFormResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CandidateFormResponse>> Get(
        string token, [FromServices] GetCandidateFormHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, ct));

    [HttpPost("documents")]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting(PublicRateLimiting.UploadPolicy)]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<DocumentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentResponse>> UploadDocument(
        string token, [FromForm] UploadCandidateDocumentRequest request, [FromServices] UploadCandidateDocumentHandler handler, CancellationToken ct)
    {
        return ToCreatedResult(await handler.HandleAsync(token, request, ct));
    }

    [HttpPost("submit")]
    [ProducesResponseType<CandidateSubmittedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateSubmittedResponse>> Submit(
        string token, SubmitCandidateRequest request, [FromServices] SubmitCandidateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, request, ct));
}
