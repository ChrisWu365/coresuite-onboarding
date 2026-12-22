using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Headers;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Keeps the bearer token of a long-lived test client valid, as the SPA does: once the access token is 10 minutes old (it ages out at
/// 15) the user signs in again for a new one. Without it a client built once (the two-tenant scenario) fails with 401 for every
/// test that uses it more than 15 minutes later, and the full suite runs longer than that. A request that carries any other token, or
/// none (a test of a bad token), is passed on untouched.
/// </summary>
internal sealed class RenewingBearerHandler(Func<Task<TokenResponse>> signIn, TokenResponse first, TimeSpan? renewAfter = null) : DelegatingHandler
{
    private readonly TimeSpan _renewAfter = renewAfter ?? TimeSpan.FromMinutes(10);

    private readonly SemaphoreSlim _renewing = new(1, 1);
    // Every token this client has held: the default header keeps the first one, which is swapped for the current one on each request.
    private readonly ConcurrentDictionary<string, byte> _held = new([new(first.AccessToken, 0)]);

    /// <summary>The access token the next request will carry.</summary>
    public string CurrentToken => _current.AccessToken;

    private volatile TokenResponse _current = first;
    private long _issued = Stopwatch.GetTimestamp();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.Headers.Authorization is { Scheme: "Bearer", Parameter: { } sent } && _held.ContainsKey(sent))
        {
            if (Stopwatch.GetElapsedTime(_issued) > _renewAfter)
            {
                await RenewAsync(ct);
            }

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _current.AccessToken);
        }

        return await base.SendAsync(request, ct);
    }

    private async Task RenewAsync(CancellationToken ct)
    {
        await _renewing.WaitAsync(ct);
        try
        {
            if (Stopwatch.GetElapsedTime(_issued) <= _renewAfter)
            {
                return;
            }

            // A full sign-in, not the refresh token: other tests sign the seeded admin out, which revokes every refresh token of the user.
            _current = await signIn();
            _held[_current.AccessToken] = 0;
            _issued = Stopwatch.GetTimestamp();
        }
        finally
        {
            _renewing.Release();
        }
    }
}
