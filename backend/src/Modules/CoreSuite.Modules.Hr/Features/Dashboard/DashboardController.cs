using CoreSuite.Modules.Hr.Features.Dashboard.Activity;
using CoreSuite.Modules.Hr.Features.Dashboard.AttentionCounts;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using CoreSuite.Modules.Hr.Features.Dashboard.Setup;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Dashboard;

[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class DashboardController : AdminControllerBase
{
    /// <summary>The whole dashboard: workforce counts, onboarding and compliance tasks, site allocation and people without a site.</summary>
    [AnyMember]
    [OpenToSiteLimited]
    [HttpGet("overview")]
    [ProducesResponseType<DashboardOverviewResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardOverviewResponse>> Overview([FromServices] DashboardOverviewHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>Which steps of setting up the company are done, as far as the member may know them.</summary>
    [AnyMember]
    [HttpGet("setup")]
    [ProducesResponseType<SetupStatusResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SetupStatusResponse>> Setup([FromServices] SetupStatusHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>The counts behind the sidebar badges: candidates to review and failed emails.</summary>
    [AnyMember]
    [OpenToSiteLimited]
    [HttpGet("attention-counts")]
    [ProducesResponseType<AttentionCountsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AttentionCountsResponse>> AttentionCounts([FromServices] AttentionCountsHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>The latest 5 audit rows, newest first, without wizard step saves or reason text; each with the subject's name when it is a candidate, an employee or a contract (the contract's employee).</summary>
    [AnyMember]
    [HttpGet("activity")]
    [ProducesResponseType<IReadOnlyList<ActivityItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ActivityItem>>> Activity([FromServices] RecentActivityHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));
}
