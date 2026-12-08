using CoreSuite.Modules.Hr.Features.Dashboard.Activity;
using CoreSuite.Modules.Hr.Features.Dashboard.ActivationQueue;
using CoreSuite.Modules.Hr.Features.Dashboard.ReviewQueue;
using CoreSuite.Modules.Hr.Features.Dashboard.SiteHeadcount;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Dashboard;

[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class DashboardController : AdminControllerBase
{
    /// <summary>Candidates in <c>PendingReview</c>, oldest submission first.</summary>
    [HttpGet("review-queue")]
    [ProducesResponseType<ReviewQueueResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ReviewQueueResponse>> ReviewQueue([FromServices] ReviewQueueHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>Candidates in <c>ReadyForActivation</c>, oldest induction signature first.</summary>
    [HttpGet("activation-queue")]
    [ProducesResponseType<ActivationQueueResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ActivationQueueResponse>> ActivationQueue([FromServices] ActivationQueueHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>Active sites by name with the number of active assignments of <c>Active</c> employees (0 included).</summary>
    [HttpGet("site-headcount")]
    [ProducesResponseType<IReadOnlyList<SiteHeadcountItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SiteHeadcountItem>>> SiteHeadcount([FromServices] SiteHeadcountHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));

    /// <summary>The latest 20 audit rows, newest first, without their reason text.</summary>
    [HttpGet("activity")]
    [ProducesResponseType<IReadOnlyList<ActivityItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ActivityItem>>> Activity([FromServices] RecentActivityHandler handler, CancellationToken ct) =>
        Ok(await handler.HandleAsync(ct));
}
