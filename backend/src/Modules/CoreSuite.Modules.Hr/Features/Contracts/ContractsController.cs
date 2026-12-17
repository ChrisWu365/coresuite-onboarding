using CoreSuite.Modules.Hr.Features.Contracts.CancelContract;
using CoreSuite.Modules.Hr.Features.Contracts.CreateContract;
using CoreSuite.Modules.Hr.Features.Contracts.ListContracts;
using CoreSuite.Modules.Hr.Features.Contracts.SendContract;
using CoreSuite.Modules.Hr.Features.Contracts.SignContract;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Contracts;

/// <summary>Employment contracts. The employee-scoped routes sit here too, so the contract workflow stays in one controller.</summary>
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class ContractsController : AdminControllerBase
{
    private const string EmployeeContractsRoute = "~/api/admin/employees/{employeeId:guid}/contracts";

    [RequirePermission(PermissionKey.ContractsRead)]
    [HttpGet(EmployeeContractsRoute)]
    [ProducesResponseType<IReadOnlyList<ContractResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ContractResponse>>> List(
        Guid employeeId, [FromServices] ListContractsHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(employeeId, ct));

    [RequirePermission(PermissionKey.ContractsManage)]
    [HttpPost(EmployeeContractsRoute)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<ContractResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ContractResponse>> Create(
        Guid employeeId, [FromForm] CreateContractRequest request, [FromServices] CreateContractHandler handler, CancellationToken ct)
    {
        return ToCreatedResult(await handler.HandleAsync(employeeId, request, ct));
    }

    [RequirePermission(PermissionKey.ContractsManage)]
    [HttpPost("{id:guid}/send")]
    [ProducesResponseType<ContractResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<ContractResponse>> Send(
        Guid id, [FromBody] SendContractRequest request, [FromServices] SendContractHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.ContractsManage)]
    [HttpPost("{id:guid}/signed")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PdfUploadRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PdfUploadRules.MaxRequestBytes)]
    [ProducesResponseType<ContractResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ContractResponse>> Sign(
        Guid id, [FromForm] SignContractRequest request, [FromServices] SignContractHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.ContractsManage)]
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<ContractResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ContractResponse>> Cancel(Guid id, [FromServices] CancelContractHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));
}
