using CoreSuite.Modules.Hr.Features.EmailTemplates.GetEmailTemplate;
using CoreSuite.Modules.Hr.Features.EmailTemplates.ListEmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailTemplates.PreviewEmailTemplate;
using CoreSuite.Modules.Hr.Features.EmailTemplates.ResetEmailTemplate;
using CoreSuite.Modules.Hr.Features.EmailTemplates.SendTestEmail;
using CoreSuite.Modules.Hr.Features.EmailTemplates.UpdateEmailTemplate;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.EmailTemplates;

/// <summary>
/// The wording of the emails the application sends. Only the four predefined templates exist; <c>{key}</c> is
/// <c>Invitation</c>, <c>ContractNotification</c>, <c>HsNotification</c> or <c>Default</c>, and any other value is a 404.
/// </summary>
[Route("api/admin/email-templates")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class EmailTemplatesController : AdminControllerBase
{
    /// <summary>Every template: the three emails, then the default layout.</summary>
    [RequirePermission(PermissionKey.EmailsRead)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EmailTemplateResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmailTemplateResponse>>> List(
        [FromServices] ListEmailTemplatesHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>One template.</summary>
    [RequirePermission(PermissionKey.EmailsRead)]
    [HttpGet("{key}")]
    [ProducesResponseType<EmailTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmailTemplateResponse>> Get(string key, [FromServices] GetEmailTemplateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(key, ct));

    /// <summary>
    /// Saves new wording. 400 names the field and the placeholder when the subject or body uses an unknown placeholder or the
    /// body lacks a required one; 409 when <c>version</c> is not the stored one (someone saved in between).
    /// </summary>
    [RequirePermission(PermissionKey.EmailsManage)]
    [HttpPut("{key}")]
    [ProducesResponseType<EmailTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmailTemplateResponse>> Update(
        string key, UpdateEmailTemplateRequest request, [FromServices] UpdateEmailTemplateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(key, request, ct));

    /// <summary>Renders unsaved wording with sample data inside the default layout. Nothing is saved or sent.</summary>
    [RequirePermission(PermissionKey.EmailsManage)]
    [HttpPost("{key}/preview")]
    [ProducesResponseType<EmailTemplatePreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmailTemplatePreviewResponse>> Preview(
        string key, EmailTemplateDraftRequest request, [FromServices] PreviewEmailTemplateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(key, request, ct));

    /// <summary>
    /// Sends the unsaved wording with sample data to the signed-in admin's own address (subject prefixed <c>[Test] </c>), nothing
    /// else. 502 when email is not configured or the send fails.
    /// </summary>
    [RequirePermission(PermissionKey.EmailsManage)]
    [HttpPost("{key}/test-email")]
    [ProducesResponseType<TestEmailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<TestEmailResponse>> SendTestEmail(
        string key, EmailTemplateDraftRequest request, [FromServices] SendTestEmailHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(key, request, ct));

    /// <summary>Restores the predefined wording and clears the last-edit information.</summary>
    [RequirePermission(PermissionKey.EmailsManage)]
    [HttpPost("{key}/reset")]
    [ProducesResponseType<EmailTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmailTemplateResponse>> Reset(
        string key, [FromServices] ResetEmailTemplateHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(key, ct));
}
