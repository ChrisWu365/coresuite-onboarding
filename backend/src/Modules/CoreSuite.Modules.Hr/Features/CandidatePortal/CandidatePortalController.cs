using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;
using CoreSuite.Modules.Hr.Features.CandidatePortal.ResendLink;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveHealth;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveIdentity;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveRightToWork;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveTaxAndBank;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;
using CoreSuite.Modules.Hr.Features.CandidatePortal.UploadCandidateDocument;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

/// <summary>
/// What a candidate can do with the secret link: read their own form, save the wizard steps, upload the proof of
/// the right to work and other documents, and submit. There is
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

    /// <summary>
    /// The read-only view for a candidate who has finished: sensitive values come masked (IRD last 3 digits, bank account
    /// last 4 digits, health answers without details). <c>409</c> while the candidate can still edit; <c>403</c> with
    /// reason <c>locked</c> once the link has expired and <c>closed</c> for a rejected application.
    /// </summary>
    [HttpGet("summary")]
    [ProducesResponseType<CandidateSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateSummaryResponse>> GetSummary(
        string token, [FromServices] GetCandidateSummaryHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, ct));

    /// <summary>
    /// Emails a new link to the address on file when the candidate's link has expired. The answer never says where it went.
    /// <c>409</c> while the link still works, <c>403</c> (<c>closed</c> / <c>locked</c>), <c>503</c> when the email could not be sent.
    /// </summary>
    [HttpPost("resend-link")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult> ResendLink(
        string token, [FromServices] ResendLinkHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(token, ct);
        return result.IsSuccess ? Accepted() : ToProblem(result.Error);
    }

    [HttpPut("identity")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<StepSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<StepSavedResponse>> SaveIdentity(
        string token, SaveIdentityRequest request, [FromServices] SaveIdentityHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, request, ct));

    [HttpPut("right-to-work")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<StepSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<StepSavedResponse>> SaveRightToWork(
        string token, SaveRightToWorkRequest request, [FromServices] SaveRightToWorkHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, request, ct));

    [HttpPut("tax-and-bank")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<StepSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<StepSavedResponse>> SaveTaxAndBank(
        string token, SaveTaxAndBankRequest request, [FromServices] SaveTaxAndBankHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, request, ct));

    [HttpPut("health")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<StepSavedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<StepSavedResponse>> SaveHealth(
        string token, SaveHealthRequest request, [FromServices] SaveHealthHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, request, ct));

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
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<CandidateSubmittedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateSubmittedResponse>> Submit(
        string token, [FromServices] SubmitCandidateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, ct));
}
