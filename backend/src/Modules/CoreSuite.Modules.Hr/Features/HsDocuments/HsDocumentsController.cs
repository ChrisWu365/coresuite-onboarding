using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.HsDocuments.AssignHsDocument;
using CoreSuite.Modules.Hr.Features.HsDocuments.CreateHsDocument;
using CoreSuite.Modules.Hr.Features.HsDocuments.EmailHsLink;
using CoreSuite.Modules.Hr.Features.HsDocuments.GetHsDocument;
using CoreSuite.Modules.Hr.Features.HsDocuments.GetHsDocumentSample;
using CoreSuite.Modules.Hr.Features.HsDocuments.ListEmployeeHsAcknowledgements;
using CoreSuite.Modules.Hr.Features.HsDocuments.ListHsDocuments;
using CoreSuite.Modules.Hr.Features.HsDocuments.PublishHsVersion;
using CoreSuite.Modules.Hr.Features.HsDocuments.RegenerateHsLink;
using CoreSuite.Modules.Hr.Features.HsDocuments.SetHsDocumentActive;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.HsDocuments;

/// <summary>Health and safety documents and their versions. PDFs are downloaded through the document content endpoint.</summary>
[Route("api/admin/hs-documents")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class HsDocumentsController : AdminControllerBase
{
    [RequirePermission(PermissionKey.HsRead)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<HsDocumentResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<HsDocumentResponse>>> List(
        [FromServices] ListHsDocumentsHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>A starter induction document (<c>.docx</c>); it carries a marker, so the upload is refused until the wording is replaced.</summary>
    [RequirePermission(PermissionKey.HsRead)]
    [HttpGet("sample")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, DocxUploadRules.ContentType)]
    public ActionResult Sample() =>
        File(GetHsDocumentSampleHandler.Handle(), DocxUploadRules.ContentType, GetHsDocumentSampleHandler.FileName);

    [RequirePermission(PermissionKey.HsRead)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<HsDocumentDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HsDocumentDetailResponse>> Get(
        Guid id, [FromServices] GetHsDocumentHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    [RequirePermission(PermissionKey.HsManage)]
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<HsDocumentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<HsDocumentResponse>> Create(
        [FromForm] CreateHsDocumentRequest request, [FromServices] CreateHsDocumentHandler handler, CancellationToken ct)
    {
        return ToCreatedResult(await handler.HandleAsync(request, ct));
    }

    [RequirePermission(PermissionKey.HsManage)]
    [HttpPost("{id:guid}/versions")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<HsDocumentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<HsDocumentResponse>> PublishVersion(
        Guid id, [FromForm] PublishHsVersionRequest request, [FromServices] PublishHsVersionHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.HsManage)]
    [HttpPost("{id:guid}/active")]
    [ProducesResponseType<HsDocumentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HsDocumentResponse>> SetActive(
        Guid id, SetHsDocumentActiveRequest request, [FromServices] SetHsDocumentActiveHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>Gives the current version to the chosen employees, or to every eligible employee; existing rows are skipped.</summary>
    [RequirePermission(PermissionKey.HsManage)]
    [HttpPost("{id:guid}/assignments")]
    [ProducesResponseType<AssignHsDocumentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssignHsDocumentResponse>> Assign(
        Guid id, AssignHsDocumentRequest request, [FromServices] AssignHsDocumentHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>Every H&amp;S acknowledgement row of one employee, all versions, by title then newest version first.</summary>
    [RequirePermission(PermissionKey.HsRead)]
    [HttpGet("~/api/admin/employees/{employeeId:guid}/hs-acknowledgements")]
    [ProducesResponseType<IReadOnlyList<EmployeeHsAcknowledgementResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<EmployeeHsAcknowledgementResponse>>> ListForEmployee(
        Guid employeeId, [FromServices] ListEmployeeHsAcknowledgementsHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(employeeId, ct));

    /// <summary>Issues a new H&amp;S link now and returns it for copying; the employee's previous link stops working.</summary>
    [RequirePermission(PermissionKey.HsManage)]
    [HttpPost("~/api/admin/employees/{employeeId:guid}/hs-link")]
    [ProducesResponseType<HsLinkResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HsLinkResponse>> RegenerateLink(
        Guid employeeId, [FromServices] RegenerateHsLinkHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(employeeId, ct));

    /// <summary>Queues an email with a fresh H&amp;S link for the background sender; one waiting email per employee.</summary>
    [RequirePermission(PermissionKey.HsManage)]
    [HttpPost("~/api/admin/employees/{employeeId:guid}/hs-link/email")]
    [ProducesResponseType<HsLinkEmailQueuedResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HsLinkEmailQueuedResponse>> EmailLink(
        Guid employeeId, [FromServices] EmailHsLinkHandler handler, CancellationToken ct) =>
        ToAcceptedResult(await handler.HandleAsync(employeeId, ct));
}
