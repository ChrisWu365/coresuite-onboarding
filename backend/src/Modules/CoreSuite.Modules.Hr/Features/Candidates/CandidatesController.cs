using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.Activate;
using CoreSuite.Modules.Hr.Features.Candidates.CreateCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.DownloadHsAcknowledgement;
using CoreSuite.Modules.Hr.Features.Candidates.GetCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;
using CoreSuite.Modules.Hr.Features.Candidates.Approve;
using CoreSuite.Modules.Hr.Features.Candidates.RegenerateLink;
using CoreSuite.Modules.Hr.Features.Candidates.Reject;
using CoreSuite.Modules.Hr.Features.Candidates.RequestChanges;
using CoreSuite.Modules.Hr.Features.Candidates.UploadDocument;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Candidates;

[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class CandidatesController : AdminControllerBase
{
    [RequirePermission(PermissionKey.CandidatesRead)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CandidateSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<CandidateSummary>>> List(
        [FromServices] ListCandidatesHandler handler,
        CancellationToken ct,
        // Status names only: the default enum binding would also take numbers, defined or not.
        [FromQuery, ModelBinder<EnumNameModelBinder<CandidateStatus>>] CandidateStatus? status = null) =>
        Ok(await handler.HandleAsync(status, ct));

    [RequirePermission(PermissionKey.CandidatesRead)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CandidateDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CandidateDetail>> Get(Guid id, [FromServices] GetCandidateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>
    /// Invites a candidate. A request that carries <c>payRate</c> without <c>pay.read</c> is refused with 403
    /// <c>permission_denied</c>; with <c>pay.read</c> a missing pay rate is 400 under <c>payRate</c>. The response's
    /// <c>submissionUrl</c> is <c>null</c> unless the caller holds <c>sensitive_data.read</c>, <c>health.read</c> and
    /// <c>pay.read</c>; the link is then emailed whatever <c>sendEmail</c> says.
    /// </summary>
    [RequirePermission(PermissionKey.CandidatesManage)]
    [HttpPost]
    [ProducesResponseType<CandidateLinkResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateLinkResponse>> Create(
        CreateCandidateRequest request, [FromServices] CreateCandidateHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(request, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Candidate.Id }, result.Value)
            : ToActionResult(result);
    }

    [RequirePermission(PermissionKey.CandidatesManage)]
    [HttpPost("{id:guid}/link")]
    [ProducesResponseType<CandidateLinkResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateLinkResponse>> RegenerateLink(
        Guid id, RegenerateLinkRequest request, [FromServices] RegenerateLinkHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.CandidatesManage)]
    [HttpPost("{id:guid}/request-changes")]
    [ProducesResponseType<CandidateDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDetail>> RequestChanges(
        Guid id, RequestChangesRequest request, [FromServices] RequestChangesHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>
    /// Approve and generate the contract: <c>PendingReview</c> to <c>ContractReady</c>. The body is optional; a new pay rate
    /// replaces the invite's rate. <c>502</c> when the PDF converter fails (nothing changed); <c>409</c> in any other status.
    /// </summary>
    [RequirePermission(PermissionKey.CandidatesManage)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [RequirePermission(PermissionKey.HealthRead)]
    [RequirePermission(PermissionKey.PayRead)]
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<ApproveResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<ApproveResponse>> Approve(
        Guid id, [FromServices] ApproveHandler handler, CancellationToken ct, [FromBody] ApproveRequest? request = null) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.CandidatesManage)]
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<CandidateDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDetail>> Reject(
        Guid id, RejectRequest request, [FromServices] RejectHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.CandidatesManage)]
    [HttpPost("{id:guid}/documents")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<DocumentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentResponse>> UploadDocument(
        Guid id, [FromForm] AdminUploadDocumentRequest request, [FromServices] AdminUploadDocumentHandler handler, CancellationToken ct)
    {
        return ToCreatedResult(await handler.HandleAsync(id, request, ct));
    }

    /// <summary>The candidate's signed H&amp;S acknowledgement as a PDF. <c>404</c> for an unknown candidate or one who has not signed yet.</summary>
    [RequirePermission(PermissionKey.CandidatesRead)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [HttpGet("{id:guid}/hs-acknowledgement")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, PdfUploadRules.ContentType)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DownloadHsAcknowledgement(
        Guid id, [FromServices] DownloadCandidateHsAcknowledgementHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : ToProblem(result.Error);
    }

    /// <summary>
    /// Activates a <c>ReadyForActivation</c> candidate: creates the employee as <c>Active</c>, moves documents and contracts and
    /// records the onboarding H&amp;S results. <c>200</c> with the employee, also for a candidate that already has one (nothing is
    /// written then); <c>409</c> in any other status, for an expired visa (<c>right_to_work_expired</c>) or a taken email.
    /// </summary>
    // sensitive_data.read too: the 409 right_to_work_expired would tell a caller without it that the visa has expired, a withheld value.
    [RequirePermission(PermissionKey.CandidatesManage)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType<EmployeeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeResponse>> Activate(
        Guid id, [FromServices] ActivateCandidateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));
}
