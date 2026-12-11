using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

/// <summary>
/// Writes one Warning when a portal request is turned away because its link is unknown (<c>link_not_found</c>) or has expired
/// (<c>expired</c>): the early sign of someone probing links (AC-18.8). Put on every public controller that serves token links.
/// The entry names the reason and the route template; the raw path holds the token and is never logged, so a link that was
/// guessed, leaked or genuinely expired cannot be read back from the log.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed partial class LogPortalRejectionsAttribute : ActionFilterAttribute
{
    public override void OnActionExecuted(ActionExecutedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (ReasonOf(context.Result) is not { } reason)
        {
            return;
        }

        var route = context.ActionDescriptor.AttributeRouteInfo?.Template ?? "unknown";
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(LogPortalRejectionsAttribute).FullName!);
        LogRejected(logger, reason, route);
    }

    // Both refusals carry their catalogue code in the "reason" extension (ResultControllerBase.ToProblem).
    private static string? ReasonOf(IActionResult? result)
    {
        if (result is not ObjectResult { Value: ProblemDetails details })
        {
            return null;
        }

        if (!details.Extensions.TryGetValue(CoreSuite.SharedKernel.ResultControllerBase.ReasonExtension, out var reason))
        {
            return null;
        }

        return (details.Status, reason as string) switch
        {
            (StatusCodes.Status404NotFound, var code) when code == PortalErrors.NotFound.Code => code,
            (StatusCodes.Status403Forbidden, var code) when code == PortalErrors.Expired.Code => code,
            _ => null,
        };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A portal request to {Route} was rejected: {Reason}.")]
    private static partial void LogRejected(ILogger logger, string reason, string route);
}
