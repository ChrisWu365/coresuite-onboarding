using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.ConvertToEmployee;
using CoreSuite.Modules.Hr.Features.Candidates.CreateCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.GetCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;
using CoreSuite.Modules.Hr.Features.Candidates.Approve;
using CoreSuite.Modules.Hr.Features.Candidates.RegenerateLink;
using CoreSuite.Modules.Hr.Features.Candidates.Reject;
using CoreSuite.Modules.Hr.Features.Candidates.RequestChanges;
using CoreSuite.Modules.Hr.Features.Candidates.StartReview;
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
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CandidateSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<CandidateSummary>>> List(
        [FromServices] ListCandidatesHandler handler,
        CancellationToken ct,
        // Status names only: the default enum binding would also take numbers, defined or not.
        [FromQuery, ModelBinder<EnumNameModelBinder<CandidateStatus>>] CandidateStatus? status = null) =>
        Ok(await handler.HandleAsync(status, ct));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CandidateDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CandidateDetail>> Get(Guid id, [FromServices] GetCandidateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    [HttpPost]
    [ProducesResponseType<CandidateLinkResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CandidateLinkResponse>> Create(
        CreateCandidateRequest request, [FromServices] CreateCandidateHandler handler, CancellationToken ct)
    {
        var created = await handler.HandleAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Candidate.Id }, created);
    }

    [HttpPost("{id:guid}/link")]
    [ProducesResponseType<CandidateLinkResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateLinkResponse>> RegenerateLink(
        Guid id, RegenerateLinkRequest request, [FromServices] RegenerateLinkHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [HttpPost("{id:guid}/start-review")]
    [ProducesResponseType<CandidateDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDetail>> StartReview(Guid id, [FromServices] StartReviewHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    [HttpPost("{id:guid}/request-changes")]
    [ProducesResponseType<CandidateDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDetail>> RequestChanges(
        Guid id, RequestChangesRequest request, [FromServices] RequestChangesHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<CandidateDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDetail>> Approve(Guid id, [FromServices] ApproveHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<CandidateDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDetail>> Reject(
        Guid id, RejectRequest request, [FromServices] RejectHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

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
        var result = await handler.HandleAsync(id, request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToActionResult(result);
    }

    [HttpPost("{id:guid}/convert")]
    [ProducesResponseType<EmployeeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeResponse>> ConvertToEmployee(
        Guid id, [FromServices] ConvertCandidateHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToActionResult(result);
    }

    private ActionResult<T> ToActionResult<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            return result.Value;
        }

        if (result.Error == CandidateErrors.NotFound)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status404NotFound);
        }

        // Every other failure is a rule of the candidate's lifecycle, reported under "status".
        ModelState.AddModelError("status", result.Error);
        return ValidationProblem(statusCode: StatusCodes.Status409Conflict);
    }
}
