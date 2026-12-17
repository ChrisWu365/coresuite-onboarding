using CoreSuite.Modules.Hr.Features.ContractTemplates.CreateContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.GetContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.GetContractTemplateSample;
using CoreSuite.Modules.Hr.Features.ContractTemplates.ListContractTemplates;
using CoreSuite.Modules.Hr.Features.ContractTemplates.PreviewContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.PublishContractTemplateVersion;
using CoreSuite.Modules.Hr.Features.ContractTemplates.SetContractTemplateActive;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates;

/// <summary>Employment agreement templates (Word files) and their versions. Originals are downloaded through the document content endpoint.</summary>
[Route("api/admin/contract-templates")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class ContractTemplatesController : AdminControllerBase
{
    [RequirePermission(PermissionKey.ContractTemplatesRead)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ContractTemplateResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ContractTemplateResponse>>> List(
        [FromServices] ListContractTemplatesHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>A starter employment agreement (<c>.docx</c>) with every merge tag; it carries a marker, so the upload is refused until the wording is replaced.</summary>
    [RequirePermission(PermissionKey.ContractTemplatesRead)]
    [HttpGet("sample")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, DocxUploadRules.ContentType)]
    public ActionResult Sample() =>
        File(GetContractTemplateSampleHandler.Handle(), DocxUploadRules.ContentType, GetContractTemplateSampleHandler.FileName);

    [RequirePermission(PermissionKey.ContractTemplatesRead)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ContractTemplateDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractTemplateDetailResponse>> Get(
        Guid id, [FromServices] GetContractTemplateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>Creates a template with version 1 from a valid <c>.docx</c>; a title already in use (ignoring case) is a 409 on <c>title</c>.</summary>
    [RequirePermission(PermissionKey.ContractTemplatesManage)]
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<ContractTemplateResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ContractTemplateResponse>> Create(
        [FromForm] CreateContractTemplateRequest request, [FromServices] CreateContractTemplateHandler handler, CancellationToken ct) =>
        ToCreatedResult(await handler.HandleAsync(request, ct));

    /// <summary>Publishes the next version of an active template; an inactive one is a 409.</summary>
    [RequirePermission(PermissionKey.ContractTemplatesManage)]
    [HttpPost("{id:guid}/versions")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<ContractTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ContractTemplateResponse>> PublishVersion(
        Guid id,
        [FromForm] PublishContractTemplateVersionRequest request,
        [FromServices] PublishContractTemplateVersionHandler handler,
        CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.ContractTemplatesManage)]
    [HttpPost("{id:guid}/active")]
    [ProducesResponseType<ContractTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractTemplateResponse>> SetActive(
        Guid id, SetContractTemplateActiveRequest request, [FromServices] SetContractTemplateActiveHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    // The PDF is a file, not a JSON body, so the return type is a plain ActionResult (see DocumentsController.Download).
    /// <summary>Merges a valid <c>.docx</c> with fixed sample data and returns it as a PDF. Nothing is stored; 502 when the converter is down.</summary>
    [RequirePermission(PermissionKey.ContractTemplatesManage)]
    [HttpPost("preview")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, PdfUploadRules.ContentType)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult> Preview(
        [FromForm] PreviewContractTemplateRequest request, [FromServices] PreviewContractTemplateHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(request, ct);
        return result.IsSuccess ? File(result.Value, PdfUploadRules.ContentType) : ToProblem(result.Error);
    }
}
