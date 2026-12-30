using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.Features.Employees.AssignSite;
using CoreSuite.Modules.Hr.Features.Employees.BulkAssignSite;
using CoreSuite.Modules.Hr.Features.Employees.EndAssignment;
using CoreSuite.Modules.Hr.Features.Employees.GetEmployee;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployeeChoices;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployeeIds;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployees;
using CoreSuite.Modules.Hr.Features.Employees.ListSensitiveViews;
using CoreSuite.Modules.Hr.Features.Employees.Offboarding;
using CoreSuite.Modules.Hr.Features.Employees.ShowPersonalDetails;
using CoreSuite.Modules.Hr.Features.Employees.UpdateEmployee;
using CoreSuite.Modules.Hr.Features.Employees.UpdateRightToWork;
using CoreSuite.Modules.Hr.Features.Employees.UploadEmployeeDocument;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Employees;

[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class EmployeesController : AdminControllerBase
{
    /// <summary>
    /// One page of employees (50 per page), newest first by default, optionally narrowed by lifecycle status, site, dashboard task
    /// and search, with the number each tab would list. <c>task</c> lists the people that task counts and also needs the task's own
    /// permission: <c>VisaExpired</c> and <c>VisaExpiresSoon</c> need <c>sensitive_data.read</c>, <c>ContractsAwaitingSignature</c> needs
    /// <c>contracts.read</c>, <c>HsOutstanding</c> and <c>HsMissing</c> need <c>hs.read</c>, <c>LastDayPassed</c> and
    /// <c>RightToWorkMissing</c> need nothing beyond <c>employees.read</c>. Without it the answer
    /// is <c>403</c> (<c>permission_denied</c>, as for any missing permission). <c>400</c> for a <c>page</c> outside 1 to 1,000,000, a
    /// <c>search</c> over 254 characters or an unknown enum name.
    /// </summary>
    [RequirePermission(PermissionKey.EmployeesRead)]
    [OpenToSiteLimited]
    [HttpGet]
    [ProducesResponseType<EmployeePage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EmployeePage>> List(
        [FromQuery] EmployeeListQuery query, [FromServices] ListEmployeesHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(query, ct));

    /// <summary>
    /// The ids of everyone the list would show on all its pages for the same filters, search and order, for selecting them all. At most
    /// the first 500 are returned; <c>totalCount</c> says how many match. <c>task</c> needs the task's own permission, as on the list
    /// (<c>403</c> <c>permission_denied</c>). <c>400</c> for a <c>search</c> over 254 characters or an unknown enum name.
    /// </summary>
    [RequirePermission(PermissionKey.EmployeesRead)]
    [OpenToSiteLimited]
    [HttpGet("ids")]
    [ProducesResponseType<EmployeeSelection>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EmployeeSelection>> ListIds(
        [FromQuery] EmployeeListFilter filter, [FromServices] ListEmployeeIdsHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(filter, ct));

    /// <summary>
    /// Assigns one site to many employees. Needs <c>employees.manage</c>. Each person is decided separately: left out are people who
    /// have left (<c>HasLeft</c>), whose own start date is after <c>startDate</c> (<c>StartsLater</c>), who already have an open
    /// assignment at the site (<c>AlreadyAssigned</c>; one whose scheduled end has passed does not count, and is closed) and unknown
    /// ids (<c>NotFound</c>). Everyone else is saved together, each with the history entry of a single assignment; nobody is emailed.
    /// With <c>validateOnly</c> nothing is saved and the answer says what would happen. <c>400</c> under <c>employeeIds</c> (1 to 500
    /// distinct), <c>siteId</c>, <c>roleAtSite</c> or <c>startDate</c>; <c>404</c> for an unknown site and <c>409</c> for a
    /// deactivated one, and then nobody is saved.
    /// </summary>
    [RequirePermission(PermissionKey.EmployeesManage)]
    [HttpPost("bulk/site")]
    [ProducesResponseType<BulkResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BulkResult>> BulkAssignSite(
        BulkAssignSiteRequest request, [FromServices] BulkAssignSiteHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(request, ct));

    /// <summary>
    /// Everyone who can be chosen in a dialog: every employee who is not <c>Inactive</c>, by name. Holds no email or other
    /// personal detail.
    /// </summary>
    [RequirePermission(PermissionKey.EmployeesRead)]
    [OpenToSiteLimited]
    [HttpGet("choices")]
    [ProducesResponseType<IReadOnlyList<EmployeeChoice>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmployeeChoice>>> ListChoices(
        [FromServices] ListEmployeeChoicesHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    [RequirePermission(PermissionKey.EmployeesRead)]
    [OpenToSiteLimited]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmployeeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeDetail>> Get(Guid id, [FromServices] GetEmployeeHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>Replace an employee's profile.</summary>
    /// <remarks>A changed email needs <c>pay.read</c> and <c>sensitive_data.read</c> (403 <c>permission_denied</c>).</remarks>
    [RequirePermission(PermissionKey.EmployeesManage)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<EmployeeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeDetail>> Update(
        Guid id, UpdateEmployeeRequest request, [FromServices] UpdateEmployeeHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>Record or correct an employee's right to work and visa expiry date.</summary>
    /// <remarks>
    /// Needs <c>employees.manage</c> and <c>sensitive_data.read</c> (403 <c>permission_denied</c>, before any lookup). Works in every
    /// lifecycle status; the candidate record is never changed. A work or student visa needs an expiry date; the other statuses accept
    /// none, and changing to one of them removes the stored date. The date may be in the past, but a new one may not be more than 10
    /// years before or after today. <c>400</c> under <c>workRightsStatus</c> or <c>visaExpiryDate</c>; <c>404</c> for an unknown
    /// employee; <c>409</c> under <c>version</c> when the employee was changed after that version was read. A request that changes
    /// nothing writes nothing. The response holds no full expiry date.
    /// </remarks>
    [RequirePermission(PermissionKey.EmployeesManage)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [HttpPut("{id:guid}/right-to-work")]
    [ProducesResponseType<EmployeeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeDetail>> UpdateRightToWork(
        Guid id, UpdateRightToWorkRequest request, [FromServices] UpdateRightToWorkHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.EmployeesManage)]
    [HttpPost("{id:guid}/offboarding")]
    [ProducesResponseType<EmployeeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeDetail>> StartOffboarding(
        Guid id, StartOffboardingRequest request, [FromServices] StartOffboardingHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.EmployeesManage)]
    [HttpPost("{id:guid}/offboarding/complete")]
    [ProducesResponseType<EmployeeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeDetail>> CompleteOffboarding(
        Guid id, [FromServices] CompleteOffboardingHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>Cancels a running offboarding: the employee returns to the earlier status. <c>409</c> in any other status.</summary>
    [RequirePermission(PermissionKey.EmployeesManage)]
    [HttpPost("{id:guid}/offboarding/cancel")]
    [ProducesResponseType<EmployeeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeDetail>> CancelOffboarding(
        Guid id, [FromServices] CancelOffboardingHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, ct));

    /// <summary>Changes the last day of a running offboarding. <c>409</c> in any other status.</summary>
    [RequirePermission(PermissionKey.EmployeesManage)]
    [HttpPut("{id:guid}/offboarding")]
    [ProducesResponseType<EmployeeDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeDetail>> ChangeLastDay(
        Guid id, ChangeLastDayRequest request, [FromServices] ChangeLastDayHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    [RequirePermission(PermissionKey.EmployeesManage)]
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
        return ToCreatedResult(await handler.HandleAsync(id, request, ct));
    }

    [RequirePermission(PermissionKey.EmployeesManage)]
    [HttpPost("{id:guid}/sites")]
    [ProducesResponseType<EmployeeSiteResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeSiteResponse>> AssignSite(
        Guid id, AssignSiteRequest request, [FromServices] AssignSiteHandler handler, CancellationToken ct)
    {
        return ToCreatedResult(await handler.HandleAsync(id, request, ct));
    }

    [RequirePermission(PermissionKey.EmployeesManage)]
    [HttpPost("{id:guid}/sites/{assignmentId:guid}/end")]
    [ProducesResponseType<EmployeeSiteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeSiteResponse>> EndAssignment(
        Guid id, Guid assignmentId, EndAssignmentRequest request, [FromServices] EndAssignmentHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, assignmentId, request, ct));

    /// <summary>
    /// Shows one card of the employee's personal details in full. Writes one log entry (the member, the card, the purpose, the time)
    /// saved before the values are returned; when the entry cannot be saved nothing is returned. <c>403</c> without
    /// <c>sensitive_data.read</c>, before any lookup; <c>404</c> for an unknown employee (no entry); <c>400</c> under <c>purpose</c>
    /// when <c>EditRightToWork</c> is sent with a part other than <c>RightToWork</c> (no entry). The response is never cached.
    /// </summary>
    [RequirePermission(PermissionKey.EmployeesRead)]
    [RequirePermission(PermissionKey.SensitiveDataRead)]
    [HttpPost("{id:guid}/personal-details")]
    [ProducesResponseType<EmployeePersonalDetailsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeePersonalDetailsResponse>> ShowPersonalDetails(
        Guid id, ShowEmployeePersonalDetailsRequest request, [FromServices] ShowEmployeePersonalDetailsHandler handler, CancellationToken ct) =>
        ToActionResult(await handler.HandleAsync(id, request, ct));

    /// <summary>
    /// Who viewed the employee's sensitive details, and those of the candidate record the employee came from (<c>asCandidate</c>),
    /// newest first, 20 per page; <c>before</c> is the id of the last entry of the previous page. <c>403</c> unless the caller holds
    /// <c>sensitive_views.read</c> (the <c>Owner</c> role).
    /// </summary>
    [RequirePermission(PermissionKey.EmployeesRead)]
    [RequirePermission(PermissionKey.SensitiveViewsRead)]
    [HttpGet("{id:guid}/sensitive-views")]
    [ProducesResponseType<SensitiveViewPage>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SensitiveViewPage>> ListSensitiveViews(
        Guid id, [FromServices] ListEmployeeSensitiveViewsHandler handler, CancellationToken ct, [FromQuery] Guid? before = null) =>
        ToActionResult(await handler.HandleAsync(id, before, ct));
}
