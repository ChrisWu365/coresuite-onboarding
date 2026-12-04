namespace CoreSuite.IntegrationTests;

/// <summary>Lets a test observe that a request is still waiting on a database lock after a fixed time.</summary>
internal static class BlockedRequest
{
    /// <summary>Returns when <paramref name="request"/> completes or <paramref name="wait"/> has passed, whichever is first.</summary>
    /// <remarks>
    /// The caller asserts on <c>request.IsCompleted</c> afterwards. The timer is cancelled when the request
    /// finishes first, so no timer outlives the call.
    /// </remarks>
    public static async Task WaitAsync(Task request, TimeSpan wait)
    {
        using var timerCancellation = new CancellationTokenSource();
        await Task.WhenAny(request, Task.Delay(wait, timerCancellation.Token));
        await timerCancellation.CancelAsync();
    }
}
