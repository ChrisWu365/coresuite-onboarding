using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>The only place file content leaves the system: administrators, by document id.</summary>
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class DocumentsController : AdminControllerBase
{
    // A file has no JSON body, so the return type is a plain ActionResult instead of ActionResult<T>;
    // the attributes describe the two possible outcomes for the OpenAPI document. The 200 is declared
    // as a Stream because that is the type the generator writes as a binary string.
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [HttpGet("{id:guid}/content")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, PdfUploadRules.ContentType, ProofUploadRules.JpegContentType, ProofUploadRules.PngContentType, DocxUploadRules.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Download(
        Guid id, [FromServices] DownloadDocumentHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess
            ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : ToProblem(result.Error);
    }
}
