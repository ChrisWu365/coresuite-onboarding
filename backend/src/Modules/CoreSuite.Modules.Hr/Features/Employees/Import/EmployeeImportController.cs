using CoreSuite.Modules.Hr.Features.Employees.Import.PreviewImport;
using CoreSuite.Modules.Hr.Features.Employees.Import.RunImport;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// Brings people who already work for the company in from a spreadsheet. Every action needs <c>employees.manage</c>,
/// <c>sites.manage</c>, <c>sensitive_data.read</c> and <c>pay.read</c>. The uploaded file is read and discarded.
/// </summary>
[Route("api/admin/employees/import")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class EmployeeImportController : AdminControllerBase
{
    /// <summary>The empty spreadsheet to fill in (<c>.xlsx</c>).</summary>
    [RequirePermission(PermissionKey.EmployeesManage)]
    [RequirePermission(PermissionKey.SitesManage)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [RequirePermission(PermissionKey.PayRead)]
    [HttpGet("template")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, ImportTemplate.ContentType)]
    public ActionResult Template() => File(ImportTemplate.Build(), ImportTemplate.ContentType, ImportTemplate.FileName);

    /// <summary>
    /// What importing the file would do, row by row; nothing is saved. <c>400</c> under <c>file</c> when the file cannot be read.
    /// </summary>
    [RequirePermission(PermissionKey.EmployeesManage)]
    [RequirePermission(PermissionKey.SitesManage)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [RequirePermission(PermissionKey.PayRead)]
    [HttpPost("preview")]
    [Consumes("multipart/form-data")]
    [ImportUploadLimit]
    [RequestSizeLimit(ImportLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportLimits.MaxRequestBytes, MemoryBufferThreshold = ImportLimits.MaxRequestBytes)]
    [ProducesResponseType<EmployeeImportPreview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EmployeeImportPreview>> Preview(
        [FromForm] PreviewImportRequest request, [FromServices] PreviewImportHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(request, ct));

    /// <summary>
    /// Imports the file: everything or nothing. <c>400</c> under <c>file</c> (unreadable, rows with errors, nothing to import) or
    /// <c>previewHash</c> (missing); <c>409</c> under <c>status</c> when the result would differ from the preview; <c>503</c> when
    /// another request holds what the import needs for too long (nothing was saved).
    /// </summary>
    [RequirePermission(PermissionKey.EmployeesManage)]
    [RequirePermission(PermissionKey.SitesManage)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [RequirePermission(PermissionKey.PayRead)]
    [HttpPost]
    [Consumes("multipart/form-data")]
    [ImportUploadLimit]
    [RequestSizeLimit(ImportLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImportLimits.MaxRequestBytes, MemoryBufferThreshold = ImportLimits.MaxRequestBytes)]
    [ProducesResponseType<EmployeeImportResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeImportResult>> Import(
        [FromForm] RunImportRequest request, [FromServices] RunImportHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(request, ct));
}
