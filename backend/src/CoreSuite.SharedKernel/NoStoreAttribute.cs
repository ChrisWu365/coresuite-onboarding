using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Net.Http.Headers;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Marks a controller's responses as never to be stored by a browser or an intermediary cache and not to be
/// content-sniffed: they carry personal data (IRD number, bank account, health answers, identity documents).
/// Set on both controller bases, so no endpoint can forget it.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class NoStoreAttribute : ResultFilterAttribute
{
    public override void OnResultExecuting(ResultExecutingContext context)
    {
        // A streamed download (slice 51) has started its response before the action ends; it has set both itself.
        if (!context.HttpContext.Response.HasStarted)
        {
            Apply(context.HttpContext.Response.Headers);
        }

        base.OnResultExecuting(context);
    }

    public static void Apply(IHeaderDictionary headers)
    {
        headers.CacheControl = "no-store";
        headers[HeaderNames.XContentTypeOptions] = "nosniff";
    }
}
