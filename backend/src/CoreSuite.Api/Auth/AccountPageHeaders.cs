namespace CoreSuite.Api.Auth;

/// <summary>
/// Every response under <c>/account</c> is never stored by a browser or a cache and never sends a <c>Referer</c> (AC-32.13): the
/// reset link holds a token, and the page behind it must not hand it to another site. Set in one place, before the page runs,
/// so a new account page cannot forget it.
/// </summary>
public static class AccountPageHeaders
{
    public static IApplicationBuilder UseAccountPageHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/account", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
                context.Response.Headers.XContentTypeOptions = "nosniff";
                return Task.CompletedTask;
            });
        }

        await next(context);
    });
}
