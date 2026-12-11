using CoreSuite.Modules.Hr.Features.CandidatePortal.ConfirmRead;
using CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadHsAcknowledgement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.DownloadInductionPdf;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetInduction;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignInduction;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitQuiz;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

/// <summary>Step 3 of the candidate's link: the locked H&amp;S documents, their quizzes and the signed declaration (the induction).</summary>
[LogPortalRejections]
[Route(RoutePrefix + "/candidates/{token}")]
[Tags("CandidatePortal")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
public sealed class CandidatePortalInductionController : PublicControllerBase
{
    /// <summary>
    /// Step 3: the candidate's locked H&amp;S versions in title order with their quiz questions (never which option is
    /// correct) and where the candidate is with each. <c>403</c> with reason <c>no_induction</c> unless the candidate is in
    /// <c>ContractSigned</c>, <c>expired</c> / <c>closed</c> as everywhere.
    /// </summary>
    [HttpGet("induction")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<InductionResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<InductionResponse>> GetInduction(
        string token, [FromServices] GetInductionHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, ct));

    /// <summary>The locked PDF of one H&amp;S version; the same access rules as <c>induction</c>. <c>404</c> when the version is not locked to the candidate.</summary>
    [HttpGet("induction/{versionId:guid}/pdf")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, PdfUploadRules.ContentType)]
    public async Task<ActionResult> DownloadInductionPdf(
        string token, Guid versionId, [FromServices] DownloadInductionPdfHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(token, versionId, ct);
        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : ToProblem(result.Error);
    }

    /// <summary>
    /// Submits the answers to the quiz of one locked version; the server scores them. All correct completes the version;
    /// otherwise the number of the wrong questions comes back (never the correct options) and the candidate may retry at once.
    /// <c>400</c> for a missing or extra answer, an option out of range, or a version without a quiz; an already completed
    /// version is returned as completed and nothing changes. Refusals as <c>induction</c>.
    /// </summary>
    [HttpPost("induction/{versionId:guid}/quiz")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<QuizResultResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<QuizResultResponse>> SubmitQuiz(
        string token, Guid versionId, SubmitQuizRequest request, [FromServices] SubmitQuizHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, versionId, request, ct));

    /// <summary>
    /// Confirms "I have read this document" for a locked version that has no quiz and completes it. <c>400</c> for a version
    /// that has a quiz; an already completed version is returned as completed. Refusals as <c>induction</c>.
    /// </summary>
    [HttpPost("induction/{versionId:guid}/read")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<InductionItem>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InductionItem>> ConfirmRead(
        string token, Guid versionId, [FromServices] ConfirmReadHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(token, versionId, ct));

    /// <summary>
    /// Signs the H&amp;S declaration once every locked version is completed: the acknowledgement PDF is generated and stored,
    /// the candidate becomes <c>ReadyForActivation</c> and the completion email is queued. <c>400</c> without the ticked
    /// declaration, without exactly one valid signature (as the agreement) or with a version not yet completed
    /// (<c>induction_incomplete</c>); <c>403</c> with reason <c>no_induction</c> unless the candidate is in <c>ContractSigned</c>
    /// (so a second signing is refused), <c>expired</c> / <c>closed</c> as everywhere; a PDF failure is a 5xx and changes nothing.
    /// </summary>
    [HttpPost("induction/sign")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [RequestSizeLimit(1_048_576)]
    [ProducesResponseType<SignInductionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SignInductionResponse>> SignInduction(
        string token, SignInductionRequest request, [FromServices] SignInductionHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(
            token, request, SigningClient.Describe(HttpContext.Connection.RemoteIpAddress), Request.Headers.UserAgent.ToString(), ct));

    /// <summary>The signed H&amp;S acknowledgement as a PDF, once the candidate has signed (<c>ReadyForActivation</c> or <c>Active</c>, until the application is closed).</summary>
    [HttpGet("hs-acknowledgement/signed")]
    [EnableRateLimiting(PublicRateLimiting.WritePolicy)]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, PdfUploadRules.ContentType)]
    public async Task<ActionResult> DownloadHsAcknowledgement(
        string token, [FromServices] DownloadHsAcknowledgementHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(token, ct);
        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : ToProblem(result.Error);
    }
}
