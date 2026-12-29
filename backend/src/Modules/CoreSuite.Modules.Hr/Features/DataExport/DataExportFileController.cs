using CoreSuite.Modules.Hr.Features.DataExport.DownloadDataExport;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>
/// The file of an export, for a plain browser download: no bearer token and no <c>X-Tenant-Id</c>. The cookie set when the
/// export was confirmed names the member, the company and the export, and the tenant middleware checks them.
/// </summary>
[ApiController]
[NoStore]
[AllowAnonymous]
[TenantAccess(TenantAccessMode.ExportTicket)]
[Route("api/data-exports")]
public sealed class DataExportFileController : ResultControllerBase
{
    /// <summary>
    /// The ZIP file <c>coresuite-export-&lt;date&gt;.zip</c>, made while it is sent. Once per export. A connection that ends
    /// early means the file is incomplete. 403 <c>ticket_invalid</c> without the cookie of this export, or when the access has
    /// ended; 409 when the export was already used or it is too late; 503 when the server is busy.
    /// </summary>
    [RequirePermission(PermissionKey.CompanyDataExport)]
    [HttpGet("{id:guid}/file")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, "application/zip")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult> Download(Guid id, [FromServices] DownloadDataExportHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, HttpContext, ct);
        return result.IsSuccess ? new EmptyResult() : ToProblem(result.Error);
    }
}
