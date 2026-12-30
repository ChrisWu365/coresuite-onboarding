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
    /// <summary>
    /// A file's content. What the caller may download depends on the file: agreements (signed or not) need
    /// <c>sensitive_data.read</c> and <c>pay.read</c>, contract template files <c>contract_templates.read</c>, H&amp;S
    /// documents <c>hs.read</c> (the file without a candidate or employee), everything else <c>sensitive_data.read</c>.
    /// Anything else is 403 <c>permission_denied</c>; an unknown id is 404 only for a caller with all four of these
    /// permissions, otherwise 403.
    /// </summary>
    [AnyMember]
    [OpenToSiteLimited]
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
