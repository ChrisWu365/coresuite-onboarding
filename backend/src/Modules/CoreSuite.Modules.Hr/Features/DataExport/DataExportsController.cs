using CoreSuite.Modules.Hr.Features.DataExport.ListDataExports;
using CoreSuite.Modules.Hr.Features.DataExport.PrepareDataExport;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>Exports of all data and files of the company.</summary>
[Route("api/admin/data-exports")]
[OpenWhileLeaving]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class DataExportsController : AdminControllerBase
{
    /// <summary>The newest 50 exports of the company, newest first.</summary>
    [RequirePermission(PermissionKey.CompanyDataExport)]
    [HttpGet]
    [ProducesResponseType<DataExportsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DataExportsResponse>> List([FromServices] ListDataExportsHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>
    /// Confirms a new export with a code of the authenticator app. 201 sets a cookie that lets this browser download the file of
    /// this export once, within 5 minutes, from <c>GET api/data-exports/{id}/file</c> (open it as a normal download, not with a
    /// script request). 400 under <c>code</c> for a wrong or used code; 409 under <c>status</c> while an export of the company is
    /// running or the account is locked; 503 when the server is busy. A new request replaces an export not yet started.
    /// </summary>
    [RequirePermission(PermissionKey.CompanyDataExport)]
    [HttpPost]
    [ProducesResponseType<DataExportResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<DataExportResponse>> Create(
        CreateDataExportRequest request, [FromServices] PrepareDataExportHandler handler, CancellationToken ct) =>
        ToCreatedResult(await handler.HandleAsync(request, Response, ct));
}
