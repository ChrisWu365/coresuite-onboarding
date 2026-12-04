using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>The only place file content leaves the system: administrators, by document id.</summary>
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class DocumentsController : AdminControllerBase
{
    // A file has no JSON body, so the return type is the typed union of the two possible results instead of
    // ActionResult<T>; the attributes describe the same two outcomes for the OpenAPI document. The 200 is
    // declared as a Stream because that is the type the generator writes as a binary string.
    [HttpGet("{id:guid}/content")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, PdfUploadRules.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<Results<FileStreamHttpResult, ProblemHttpResult>> Download(
        Guid id, [FromServices] DownloadDocumentHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess
            ? TypedResults.File(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : TypedResults.Problem(detail: result.Error.Message, statusCode: StatusCodes.Status404NotFound);
    }
}
