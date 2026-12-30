using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using CoreSuite.Modules.Hr.Features.Candidates.ListCandidates;
using CoreSuite.Modules.Hr.Features.Candidates.ListReadyIds;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>The activation of several candidates at once.</summary>
public sealed partial class CandidatesController
{
    /// <summary>
    /// The ids of the <c>ReadyForActivation</c> candidates among those the list matches with the same filters, search and order:
    /// at most the first 500, with the number of all of them. <c>400</c> as the list. Needs the permissions of activating.
    /// </summary>
    [RequirePermission(PermissionKey.CandidatesManage)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [HttpGet("ready-ids")]
    [ProducesResponseType<CandidateSelection>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CandidateSelection>> ListReadyIds(
        [FromQuery] CandidateListFilter filter, [FromServices] ListReadyCandidateIdsHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(filter, ct));

    /// <summary>
    /// Activates the candidates one by one, each as <c>activate</c> does and in a transaction of its own; with
    /// <c>validateOnly</c> it only says what would happen. A refusal is the outcome of that person, never a <c>409</c>.
    /// <c>400</c> under <c>candidateIds</c> for none, more than 500 in a check or more than 25 in an activation.
    /// </summary>
    // sensitive_data.read too, as the single activation: an outcome tells that a visa has expired, a withheld value.
    [RequirePermission(PermissionKey.CandidatesManage)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [HttpPost("bulk/activate")]
    [ProducesResponseType<BulkActivationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkActivationResult>> BulkActivate(
        BulkActivateRequest request, [FromServices] BulkActivateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(request, ct));
}
