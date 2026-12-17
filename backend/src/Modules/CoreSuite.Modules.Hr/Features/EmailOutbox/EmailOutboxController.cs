using CoreSuite.Modules.Hr.Features.EmailOutbox.ListEmailOutbox;
using CoreSuite.Modules.Hr.Features.EmailOutbox.RetryEmail;
using CoreSuite.Modules.Hr.Features.EmailOutbox.RetryFailedEmails;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.EmailOutbox;

/// <summary>The emails the background sender sends, and a way to retry the ones that failed.</summary>
[Route("api/admin/email-outbox")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class EmailOutboxController : AdminControllerBase
{
    /// <summary>One page of email jobs (50 per page), newest first, optionally of one status.</summary>
    [RequirePermission(PermissionKey.EmailsRead)]
    [HttpGet]
    [ProducesResponseType<EmailOutboxPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EmailOutboxPageResponse>> List(
        [FromServices] ListEmailOutboxHandler handler,
        CancellationToken ct,
        [FromQuery, ModelBinder<EnumNameModelBinder<EmailOutboxStatus>>] EmailOutboxStatus? status = null,
        [FromQuery] int page = 1) =>
        ToActionResult(await handler.HandleAsync(status, page, ct));

    /// <summary>Puts one failed email back in the queue.</summary>
    [RequirePermission(PermissionKey.EmailsManage)]
    [HttpPost("{id:guid}/retry")]
    [ProducesResponseType<EmailOutboxItemResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmailOutboxItemResponse>> Retry(
        Guid id, [FromServices] RetryEmailHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>Retries the newest failed email of every employee who has none waiting; the rest are skipped.</summary>
    [RequirePermission(PermissionKey.EmailsManage)]
    [HttpPost("retry-failed")]
    [ProducesResponseType<RetryFailedEmailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RetryFailedEmailsResponse>> RetryFailed(
        [FromServices] RetryFailedEmailsHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(ct));
}
