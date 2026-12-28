using CoreSuite.Modules.Hr.Features.Candidates.CloseCandidate;
using CoreSuite.Modules.Hr.Features.Candidates.CorrectInvitation;
using CoreSuite.Modules.Hr.Features.Candidates.RequestChanges;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>What HR does to a candidate who is still on the way in: close, correct, ask for changes.</summary>
public sealed partial class CandidatesController
{
    /// <summary>
    /// Closes the candidate; final, and the candidate is not emailed. Before the agreement is signed send <c>reason</c>; for a
    /// <c>ContractSigned</c> or <c>ReadyForActivation</c> candidate send <c>outcome</c> with its fields. Closing records what
    /// happened and does not end a signed agreement. <c>400</c> for a missing or unexpected outcome or field, under its name;
    /// <c>409</c> once active or closed.
    /// </summary>
    [RequirePermission(PermissionKey.CandidatesManage)]
    [HttpPost("{id:guid}/close")]
    [ProducesResponseType<CandidateDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDetail>> Close(
        Guid id, CloseCandidateRequest request, [FromServices] CloseCandidateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>
    /// Corrects the invitation of an <c>Invited</c> candidate. A changed email replaces the link and emails it. <c>403</c> for a
    /// <c>payRate</c> or a changed email without <c>pay.read</c>, and for a changed email of a candidate who entered details
    /// without <c>sensitive_data.read</c> and <c>health.read</c> as well. <c>409</c> under <c>email</c> for a taken address, and in any other status.
    /// </summary>
    [RequirePermission(PermissionKey.CandidatesManage)]
    [HttpPut("{id:guid}/invitation")]
    [ProducesResponseType<CorrectInvitationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CorrectInvitationResponse>> CorrectInvitation(
        Guid id, CorrectInvitationRequest request, [FromServices] CorrectInvitationHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>Sends a <c>PendingReview</c> candidate back to edit and emails them the reason and a new link.</summary>
    [RequirePermission(PermissionKey.CandidatesManage)]
    [HttpPost("{id:guid}/request-changes")]
    [ProducesResponseType<RequestChangesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RequestChangesResponse>> RequestChanges(
        Guid id, RequestChangesRequest request, [FromServices] RequestChangesHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));
}
