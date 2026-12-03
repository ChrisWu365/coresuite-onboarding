using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Employees.GetEmployee;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployees;
using CoreSuite.Modules.Hr.Features.Employees.UpdateEmployee;
using CoreSuite.Modules.Hr.Features.Employees.UploadEmployeeDocument;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Employees;

[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class EmployeesController : AdminControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EmployeeSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<EmployeeSummary>>> List(
        [FromServices] ListEmployeesHandler handler,
        CancellationToken ct,
        // Status names only: the default enum binding would also take numbers, defined or not.
        [FromQuery, ModelBinder<EnumNameModelBinder<LifecycleStatus>>] LifecycleStatus? lifecycleStatus = null) =>
        Ok(await handler.HandleAsync(lifecycleStatus, ct));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmployeeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeDetail>> Get(Guid id, [FromServices] GetEmployeeHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    [HttpPut("{id:guid}")]
    [ProducesResponseType<EmployeeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeDetail>> Update(
        Guid id, UpdateEmployeeRequest request, [FromServices] UpdateEmployeeHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [HttpPost("{id:guid}/documents")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<DocumentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentResponse>> UploadDocument(
        Guid id, [FromForm] UploadEmployeeDocumentRequest request, [FromServices] UploadEmployeeDocumentHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToActionResult(result);
    }

    private ActionResult<T> ToActionResult<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            return result.Value;
        }

        if (result.Error == EmployeeErrors.NotFound)
        {
            return Problem(detail: result.Error, statusCode: StatusCodes.Status404NotFound);
        }

        // A rule the validator did not catch: the entity refused the values.
        ModelState.AddModelError("profile", result.Error);
        return ValidationProblem(statusCode: StatusCodes.Status400BadRequest);
    }
}
