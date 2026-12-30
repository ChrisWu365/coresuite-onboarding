using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace CoreSuite.IntegrationTests;

/// <summary>What the pipeline made of a request's client address and scheme once forwarded headers had run.</summary>
public sealed record SeenClient(IPAddress? RemoteIp, string Scheme);

/// <summary>
/// The test server has no socket, so no remote address. This puts one in front of the whole pipeline (header
/// <c>X-Test-Remote-Ip</c>, default loopback) and records, per <c>X-Test-Id</c>, what the request looked like
/// after the application's own forwarded-headers middleware had run.
/// </summary>
public sealed class ClientAddressFilter : IStartupFilter
{
    public const string RemoteIpHeader = "X-Test-Remote-Ip";

    public const string IdHeader = "X-Test-Id";

    public ConcurrentDictionary<string, SeenClient> Seen { get; } = new();

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, pipeline) =>
        {
            var header = context.Request.Headers[RemoteIpHeader].ToString();
            context.Connection.RemoteIpAddress = IPAddress.TryParse(header, out var ip) ? ip : IPAddress.Loopback;
            try
            {
                await pipeline();
            }
            finally
            {
                // Also for a request that failed or was aborted: a test can wait for its end.
                if (context.Request.Headers[IdHeader].ToString() is { Length: > 0 } id)
                {
                    Seen[id] = new SeenClient(context.Connection.RemoteIpAddress, context.Request.Scheme);
                }
            }
        });
        next(app);
    };
}
