using CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadAgreement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadSignedAgreement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetAgreement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;
using CoreSuite.Modules.Hr.Features.CandidatePortal.ResendLink;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveHealth;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveIdentity;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveRightToWork;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveTaxAndBank;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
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
/// the right to work and other documents, and submit; once the agreement is generated they read its terms and download
/// the unsigned draft. That draft is the only file content served here; every other file goes to administrators only.
/// </summary>
[LogPortalRejections]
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

    /// <summary>
    /// Step 2: the terms of the generated agreement. <c>403</c> with reason <c>no_agreement</c> unless the candidate is in
    /// <c>ContractReady</c>, <c>expired</c> / <c>closed</c> as everywhere.
    /// </summary>
    [HttpGet("agreement")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<CandidateAgreementResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CandidateAgreementResponse>> GetAgreement(
        string token, [FromServices] GetAgreementHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, ct));

    /// <summary>The unsigned draft of the agreement as a PDF; the same access rules as <c>agreement</c>.</summary>
    [HttpGet("agreement/pdf")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, PdfUploadRules.ContentType)]
    public async Task<ActionResult> DownloadAgreement(
        string token, [FromServices] DownloadAgreementHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(token, ct);
        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : ToProblem(result.Error);
    }

    /// <summary>
    /// Signs the agreement electronically: the PDF is sealed with a footer and a Certificate of Completion page and stored,
    /// the candidate becomes <c>ContractSigned</c>, and a confirmation email with the copy follows (<c>emailSent</c>
    /// is false when it failed; the signing stands). <c>400</c> without consent, without exactly one signature, with an
    /// invalid image, or when the typed name differs from the legal name; <c>403</c> with reason <c>no_agreement</c> unless
    /// the candidate is in <c>ContractReady</c> (so a second signing is refused), <c>expired</c> / <c>closed</c> as everywhere.
    /// </summary>
    [HttpPost("agreement/sign")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [RequestSizeLimit(1_048_576)]
    [ProducesResponseType<SignAgreementResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SignAgreementResponse>> SignAgreement(
        string token, SignAgreementRequest request, [FromServices] SignAgreementHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(
            token, request, SigningClient.Describe(HttpContext.Connection.RemoteIpAddress), Request.Headers.UserAgent.ToString(), ct));

    /// <summary>The sealed signed agreement as a PDF, once the candidate has signed (<c>ContractSigned</c> or later, until the link expires or the application is closed).</summary>
    [HttpGet("agreement/signed")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, PdfUploadRules.ContentType)]
    public async Task<ActionResult> DownloadSignedAgreement(
        string token, [FromServices] DownloadSignedAgreementHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(token, ct);
        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : ToProblem(result.Error);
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
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<CandidateSubmittedResponse>> Submit(
        string token, [FromServices] SubmitCandidateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, ct));
}
