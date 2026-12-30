using System.Diagnostics;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Tells when the server is done with one request, also with one the client has cancelled: ASP.NET Core stops the request's
/// activity after the whole pipeline, exception handling and its log entries included. The trace id sent along names the
/// request, so requests of collections that run in parallel do not count.
/// </summary>
internal sealed class RequestEnd : IDisposable
{
    private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ActivityTraceId _trace = ActivityTraceId.CreateRandom();
    private readonly ActivityListener _listener;

    public RequestEnd()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == _trace)
                {
                    _done.TrySetResult();
                }
            },
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public HttpRequestMessage Get(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("traceparent", $"00-{_trace}-{ActivitySpanId.CreateRandom()}-01");
        return request;
    }

    /// <summary>Fails when the server is not done in time.</summary>
    public Task WaitAsync(TimeSpan patience) => _done.Task.WaitAsync(patience);

    public void Dispose() => _listener.Dispose();
}
